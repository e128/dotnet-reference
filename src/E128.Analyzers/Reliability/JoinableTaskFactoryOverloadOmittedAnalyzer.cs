using System;
using System.Collections.Immutable;
using E128.Analyzers.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128307: Flags a call or object creation that omits a <c lang="csharp">JoinableTaskFactory</c> or
///     <c lang="csharp">JoinableTaskContext</c> when a sibling overload accepts one. Equivalent to
///     Microsoft.VisualStudio.Threading.Analyzers VSTHRD012.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class JoinableTaskFactoryOverloadOmittedAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128307";

    private const string JoinableTaskFactoryTypeName = "Microsoft.VisualStudio.Threading.JoinableTaskFactory";

    private const string JoinableTaskContextTypeName = "Microsoft.VisualStudio.Threading.JoinableTaskContext";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Overload that accepts a JoinableTaskFactory is available",
        "This call omits the JoinableTaskFactory. Call the overload that accepts one, or pass null to opt out.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A type or method that accepts a JoinableTaskFactory or JoinableTaskContext can avoid deadlocks with the main thread when the caller supplies one. The rule reports a call whose sibling overload adds exactly one such parameter. Pass null to opt out. Equivalent to VSTHRD012. The rule needs a Microsoft.VisualStudio.Threading reference.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(OnCompilationStart);
    }

    private static void OnCompilationStart(CompilationStartAnalysisContext context)
    {
        if (XunitTestHelper.IsTestCompilation(context.Compilation, context.CancellationToken))
        {
            return;
        }

        var factory = context.Compilation.GetTypeByMetadataName(JoinableTaskFactoryTypeName);
        var factoryContext = context.Compilation.GetTypeByMetadataName(JoinableTaskContextTypeName);
        if (factory is null && factoryContext is null)
        {
            return;
        }

        context.RegisterSyntaxNodeAction(
            nodeContext => AnalyzeInvocation(nodeContext, factory, factoryContext),
            SyntaxKind.InvocationExpression);
        context.RegisterSyntaxNodeAction(
            nodeContext => AnalyzeCreation(nodeContext, factory, factoryContext),
            SyntaxKind.ObjectCreationExpression);
        context.RegisterSyntaxNodeAction(
            nodeContext => AnalyzeCreation(nodeContext, factory, factoryContext),
            SyntaxKind.ImplicitObjectCreationExpression);
    }

    private static void AnalyzeInvocation(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? factory,
        INamedTypeSymbol? factoryContext)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol
            is not IMethodSymbol { MethodKind: MethodKind.Ordinary } called)
        {
            return;
        }

        SyntaxNode name = invocation.Expression is MemberAccessExpressionSyntax access
            ? access.Name
            : invocation.Expression;

        Check(context, called, name.GetLocation(), factory, factoryContext);
    }

    private static void AnalyzeCreation(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? factory,
        INamedTypeSymbol? factoryContext)
    {
        var creation = (BaseObjectCreationExpressionSyntax)context.Node;
        if (context.SemanticModel.GetSymbolInfo(creation, context.CancellationToken).Symbol
            is not IMethodSymbol { MethodKind: MethodKind.Constructor } called)
        {
            return;
        }

        var location = creation is ObjectCreationExpressionSyntax explicitCreation
            ? explicitCreation.Type.GetLocation()
            : creation.NewKeyword.GetLocation();

        Check(context, called, location, factory, factoryContext);
    }

    private static void Check(
        SyntaxNodeAnalysisContext context,
        IMethodSymbol called,
        Location location,
        INamedTypeSymbol? factory,
        INamedTypeSymbol? factoryContext)
    {
        if (called.IsGenericMethod || HasFactoryParameter(called, factory, factoryContext))
        {
            return;
        }

        foreach (var member in called.ContainingType.GetMembers(called.Name))
        {
            if (member is IMethodSymbol sibling
                && IsSibling(called, sibling, factory, factoryContext)
                && context.SemanticModel.IsAccessible(context.Node.SpanStart, sibling))
            {
                context.ReportDiagnostic(Diagnostic.Create(Rule, location));
                return;
            }
        }
    }

    private static bool IsSibling(
        IMethodSymbol called,
        IMethodSymbol candidate,
        INamedTypeSymbol? factory,
        INamedTypeSymbol? factoryContext)
    {
        if (SymbolEqualityComparer.Default.Equals(called, candidate)
            || candidate.MethodKind != called.MethodKind
            || candidate.IsStatic != called.IsStatic
            || candidate.IsGenericMethod
            || candidate.Parameters.Length != called.Parameters.Length + 1
            || IsObsolete(candidate))
        {
            return false;
        }

        var factoryIndex = FindSingleRequiredFactoryIndex(candidate, factory, factoryContext);
        return factoryIndex >= 0 && RemainingParametersMatch(called, candidate, factoryIndex);
    }

    private static int FindSingleRequiredFactoryIndex(
        IMethodSymbol candidate,
        INamedTypeSymbol? factory,
        INamedTypeSymbol? factoryContext)
    {
        var factoryIndex = -1;
        for (var i = 0; i < candidate.Parameters.Length; i++)
        {
            if (!IsFactoryType(candidate.Parameters[i].Type, factory, factoryContext))
            {
                continue;
            }

            if (factoryIndex >= 0 || IsOptional(candidate.Parameters[i]))
            {
                return -1;
            }

            factoryIndex = i;
        }

        return factoryIndex;
    }

    private static bool RemainingParametersMatch(IMethodSymbol called, IMethodSymbol candidate, int skipIndex)
    {
        var calledIndex = 0;
        for (var i = 0; i < candidate.Parameters.Length; i++)
        {
            if (i == skipIndex)
            {
                continue;
            }

            var expected = called.Parameters[calledIndex++];
            var actual = candidate.Parameters[i];
            if (actual.RefKind != expected.RefKind
                || !SymbolEqualityComparer.Default.Equals(actual.Type, expected.Type))
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasFactoryParameter(
        IMethodSymbol method,
        INamedTypeSymbol? factory,
        INamedTypeSymbol? factoryContext)
    {
        foreach (var parameter in method.Parameters)
        {
            if (IsFactoryType(parameter.Type, factory, factoryContext))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsFactoryType(
        ITypeSymbol type,
        INamedTypeSymbol? factory,
        INamedTypeSymbol? factoryContext)
    {
        return TypeSymbols.Matches(type, factory) || TypeSymbols.Matches(type, factoryContext);
    }

    private static bool IsOptional(IParameterSymbol parameter)
    {
        if (parameter.IsOptional)
        {
            return true;
        }

        foreach (var attribute in parameter.GetAttributes())
        {
            if (TypeSymbols.IsNamed(attribute.AttributeClass, "OptionalAttribute", "System.Runtime.InteropServices"))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsObsolete(IMethodSymbol method)
    {
        foreach (var attribute in method.GetAttributes())
        {
            if (TypeSymbols.IsNamed(attribute.AttributeClass, "ObsoleteAttribute", "System"))
            {
                return true;
            }
        }

        return false;
    }
}
