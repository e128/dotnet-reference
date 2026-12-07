using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Security;

/// <summary>
///     E128293: Flags a type activated from a run-time name or from bytes loaded at run time.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RuntimeTypeActivationAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128293";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Type is activated from a run-time name or bytes",
        "The code activates or loads a type from run-time data, so the executed type is not fixed at build time",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true,
        "Activator.CreateInstance over Type.GetType or Assembly.GetType, and Assembly.Load or " +
        "AssemblyLoadContext.LoadFromStream, run whatever the name or bytes select.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            var assembly = start.Compilation.GetTypeByMetadataName("System.Reflection.Assembly");
            var loadContext = start.Compilation.GetTypeByMetadataName(
                "System.Runtime.Loader.AssemblyLoadContext");

            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeInvocation(nodeContext, assembly, loadContext),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void AnalyzeInvocation(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? assembly,
        INamedTypeSymbol? loadContext)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol
            is not IMethodSymbol method)
        {
            return;
        }

        if (IsActivatorCreateInstance(method)
            && FirstArgument(invocation) is { } typeArgument
            && FlowsFromNonConstantLookup(
                typeArgument,
                context.SemanticModel,
                context.CancellationToken))
        {
            Report(context, typeArgument);
            return;
        }

        if (IsAssemblyLoad(method, assembly)
            && HasNonConstantBytes(invocation, context.SemanticModel, context.CancellationToken))
        {
            Report(context, invocation);
            return;
        }

        if (!TypeSymbols.Matches(method.ContainingType, loadContext)
            || !string.Equals(method.Name, "LoadFromStream", StringComparison.Ordinal))
        {
            return;
        }

        Report(context, invocation);
    }

    private static bool FlowsFromNonConstantLookup(
        ExpressionSyntax argument,
        SemanticModel semanticModel,
        System.Threading.CancellationToken cancellationToken)
    {
        if (argument is InvocationExpressionSyntax lookup)
        {
            return IsNonConstantLookup(lookup, semanticModel, cancellationToken);
        }

        if (semanticModel.GetSymbolInfo(argument, cancellationToken).Symbol is not ILocalSymbol local)
        {
            return false;
        }

        foreach (var reference in local.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax(cancellationToken)
                    is VariableDeclaratorSyntax { Initializer.Value: InvocationExpressionSyntax initializer }
                && IsNonConstantLookup(initializer, semanticModel, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsNonConstantLookup(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        System.Threading.CancellationToken cancellationToken)
    {
        return IsReflectionTypeLookup(invocation, semanticModel, cancellationToken)
               && HasNonConstantName(invocation, semanticModel, cancellationToken);
    }

    private static bool IsActivatorCreateInstance(IMethodSymbol method)
    {
        return TypeSymbols.IsNamed(method.ContainingType, "Activator", "System")
               && string.Equals(method.Name, "CreateInstance", StringComparison.Ordinal);
    }

    private static bool IsReflectionTypeLookup(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        System.Threading.CancellationToken cancellationToken)
    {
        if (semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method
            || !string.Equals(method.Name, "GetType", StringComparison.Ordinal))
        {
            return false;
        }

        return TypeSymbols.IsNamed(method.ContainingType, "Type", "System")
               || TypeSymbols.IsNamed(method.ContainingType, "Assembly", "System.Reflection");
    }

    private static bool HasNonConstantName(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        System.Threading.CancellationToken cancellationToken)
    {
        return FirstArgument(invocation) is { } argument
               && !ConstantStringValue.IsHardcodedString(argument, semanticModel, cancellationToken);
    }

    private static bool IsAssemblyLoad(IMethodSymbol method, INamedTypeSymbol? assembly)
    {
        if (!TypeSymbols.Matches(method.ContainingType, assembly)
            || !string.Equals(method.Name, "Load", StringComparison.Ordinal)
            || method.Parameters.IsEmpty)
        {
            return false;
        }

        return method.Parameters[0].Type is IArrayTypeSymbol
        {
            ElementType.SpecialType: SpecialType.System_Byte
        }
               || TypeSymbols.IsNamed(method.Parameters[0].Type, "Stream", "System.IO");
    }

    private static bool HasNonConstantBytes(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        System.Threading.CancellationToken cancellationToken)
    {
        return FirstArgument(invocation) is { } argument
               && ConstantSources.Classify(argument, semanticModel, cancellationToken)
                  is not ConstantSourceKind.ByteArray;
    }

    private static ExpressionSyntax? FirstArgument(InvocationExpressionSyntax invocation)
    {
        return invocation.ArgumentList.Arguments.Count is 0
            ? null
            : invocation.ArgumentList.Arguments[0].Expression;
    }

    private static void Report(SyntaxNodeAnalysisContext context, SyntaxNode node)
    {
        context.ReportDiagnostic(Diagnostic.Create(Rule, node.GetLocation()));
    }
}
