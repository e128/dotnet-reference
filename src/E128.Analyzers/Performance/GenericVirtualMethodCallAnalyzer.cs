using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class GenericVirtualMethodCallAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128410";

    private const int AggressiveInliningFlag = 0x0100;

    private const int MaxHotPathStatements = 8;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Generic virtual method call performs a runtime lookup",
        "Generic virtual method '{0}' performs a runtime lookup on every call — seal the receiver, call a non-generic virtual overload, or use a concrete type",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "A generic virtual method cannot use a fixed vtable slot. The runtime resolves the target through a helper lookup, " +
        "which blocks inlining and costs several times a normal virtual call.",
        customTags: WellKnownDiagnosticTags.CompilationEnd);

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
            var candidates = new ConcurrentBag<Candidate>();
            var overriddenMethods = new ConcurrentDictionary<IMethodSymbol, byte>(SymbolEqualityComparer.Default);
            var methodImplType = start.Compilation.GetTypeByMetadataName(
                "System.Runtime.CompilerServices.MethodImplAttribute");
            start.RegisterSymbolAction(
                symbolContext => CollectOverrides(symbolContext, overriddenMethods),
                SymbolKind.Method);
            start.RegisterSyntaxNodeAction(
                nodeContext => CollectCandidate(nodeContext, candidates, methodImplType),
                SyntaxKind.InvocationExpression);
            start.RegisterCompilationEndAction(
                endContext => ReportCandidates(endContext, candidates, overriddenMethods));
        });
    }

    private static void CollectOverrides(
        SymbolAnalysisContext context,
        ConcurrentDictionary<IMethodSymbol, byte> overriddenMethods)
    {
        if (context.Symbol is not IMethodSymbol { IsOverride: true } method)
        {
            return;
        }

        for (var overridden = method.OverriddenMethod; overridden is not null; overridden = overridden.OverriddenMethod)
        {
            _ = overriddenMethods.TryAdd(overridden.OriginalDefinition, 0);
        }
    }

    private static void CollectCandidate(
        SyntaxNodeAnalysisContext context,
        ConcurrentBag<Candidate> candidates,
        INamedTypeSymbol? methodImplType)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol
                is not IMethodSymbol method
            || method.IsStatic
            || method.OriginalDefinition.TypeParameters.Length is 0
            || !IsVirtualMethod(method)
            || method.IsSealed
            || !IsHotPath(invocation, context, methodImplType))
        {
            return;
        }

        var receiverType = GetReceiverType(invocation, context.SemanticModel, context.CancellationToken);
        if (receiverType is not INamedTypeSymbol { IsValueType: false, IsSealed: false } receiver)
        {
            return;
        }

        candidates.Add(new Candidate(invocation.GetLocation(), method, receiver));
    }

    private static bool IsHotPath(
        InvocationExpressionSyntax invocation,
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? methodImplType)
    {
        if (IsInUnboundedLoop(invocation, context))
        {
            return true;
        }

        var function = invocation.FirstAncestorOrSelf<SyntaxNode>(static node =>
            node is BaseMethodDeclarationSyntax
                or AccessorDeclarationSyntax
                or LocalFunctionStatementSyntax
                or AnonymousFunctionExpressionSyntax);
        if (function is null or AnonymousFunctionExpressionSyntax)
        {
            return false;
        }

        var method = GetFunctionSymbol(function, context.SemanticModel, context.CancellationToken);
        if (method is null)
        {
            return false;
        }

        return HasAggressiveInlining(method, methodImplType)
               || (IsValueReturningMethod(method) && IsHotFunctionShape(function));
    }

    private static bool IsInUnboundedLoop(
        InvocationExpressionSyntax invocation,
        SyntaxNodeAnalysisContext context)
    {
        return LoopContext.FindEnclosingLoopBody(invocation) is not null
               && !LoopContext.HasConstantBound(
                   invocation,
                   context.SemanticModel,
                   context.CancellationToken);
    }

    private static bool IsValueReturningMethod(IMethodSymbol method)
    {
        return !method.ReturnsVoid
               && method.ReturnType.IsValueType
               && !method.ReturnsByRef;
    }

    private static bool IsHotFunctionShape(SyntaxNode function)
    {
        return !ContainsLoopOrSwitch(function) && CountStatements(function) <= MaxHotPathStatements;
    }

    private static IMethodSymbol? GetFunctionSymbol(
        SyntaxNode function,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return function switch
        {
            MethodDeclarationSyntax method => model.GetDeclaredSymbol(method, cancellationToken),
            AccessorDeclarationSyntax accessor => model.GetDeclaredSymbol(accessor, cancellationToken),
            LocalFunctionStatementSyntax localFunction => model.GetDeclaredSymbol(localFunction, cancellationToken),
            _ => null
        };
    }

    private static bool HasAggressiveInlining(IMethodSymbol method, INamedTypeSymbol? methodImplType)
    {
        if (methodImplType is null)
        {
            return false;
        }

        foreach (var attribute in method.GetAttributes())
        {
            if (IsAggressiveInliningAttribute(attribute, methodImplType))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsAggressiveInliningAttribute(AttributeData attribute, INamedTypeSymbol methodImplType)
    {
        return attribute.AttributeClass is { } attributeClass
               && SymbolEqualityComparer.Default.Equals(attributeClass, methodImplType)
               && attribute.ConstructorArguments.Length is 1
               && TryGetFlags(attribute.ConstructorArguments[0].Value, out var flags)
               && (flags & AggressiveInliningFlag) is AggressiveInliningFlag;
    }

    private static bool TryGetFlags(object? value, out int flags)
    {
        if (value is int intValue)
        {
            flags = intValue;
            return true;
        }

        if (value is short shortValue)
        {
            flags = shortValue;
            return true;
        }

        flags = 0;
        return false;
    }

    private static bool ContainsLoopOrSwitch(SyntaxNode function)
    {
        foreach (var node in function.DescendantNodes(static node =>
                     node is not AnonymousFunctionExpressionSyntax and not LocalFunctionStatementSyntax))
        {
            if (node is ForStatementSyntax
                or CommonForEachStatementSyntax
                or WhileStatementSyntax
                or DoStatementSyntax
                or SwitchStatementSyntax
                or SwitchExpressionSyntax)
            {
                return true;
            }
        }

        return false;
    }

    private static int CountStatements(SyntaxNode function)
    {
        var count = 0;
        foreach (var node in function.DescendantNodes(static node =>
                     node is not AnonymousFunctionExpressionSyntax and not LocalFunctionStatementSyntax))
        {
            if (node is StatementSyntax)
            {
                count++;
            }
        }

        return count;
    }

    private static bool IsVirtualMethod(IMethodSymbol method)
    {
        return method.IsVirtual
               || method.IsAbstract
               || method.IsOverride
               || method.ContainingType.TypeKind is TypeKind.Interface;
    }

    private static ITypeSymbol? GetReceiverType(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return invocation.Expression switch
        {
            MemberAccessExpressionSyntax access =>
                model.GetTypeInfo(access.Expression, cancellationToken).Type,
            MemberBindingExpressionSyntax => GetConditionalReceiverType(invocation, model, cancellationToken),
            IdentifierNameSyntax or GenericNameSyntax => GetImplicitReceiverType(invocation, model, cancellationToken),
            _ => null
        };
    }

    private static ITypeSymbol? GetConditionalReceiverType(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        for (var current = invocation.Parent; current is not null; current = current.Parent)
        {
            if (current is ConditionalAccessExpressionSyntax conditional)
            {
                return model.GetTypeInfo(conditional.Expression, cancellationToken).Type;
            }
        }

        return null;
    }

    private static ITypeSymbol? GetImplicitReceiverType(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return model.GetEnclosingSymbol(invocation.SpanStart, cancellationToken)?.ContainingType;
    }

    private static void ReportCandidates(
        CompilationAnalysisContext context,
        ConcurrentBag<Candidate> candidates,
        ConcurrentDictionary<IMethodSymbol, byte> overriddenMethods)
    {
        foreach (var candidate in candidates)
        {
            if (ShouldReport(candidate, overriddenMethods))
            {
                context.ReportDiagnostic(Diagnostic.Create(Rule, candidate.Location, candidate.Method.Name));
            }
        }
    }

    private static bool ShouldReport(
        Candidate candidate,
        ConcurrentDictionary<IMethodSymbol, byte> overriddenMethods)
    {
        var method = candidate.Method;
        var receiver = candidate.ReceiverType;
        var original = method.OriginalDefinition;

        if (receiver.TypeKind is TypeKind.Interface
            || IsMetadataType(receiver)
            || IsMetadataType(original.ContainingType))
        {
            return true;
        }

        if (method.IsOverride || method.IsAbstract)
        {
            return true;
        }

        return overriddenMethods.ContainsKey(original);
    }

    private static bool IsMetadataType(INamedTypeSymbol type)
    {
        return type.OriginalDefinition.DeclaringSyntaxReferences.IsEmpty;
    }

    private sealed class Candidate(Location location, IMethodSymbol method, INamedTypeSymbol receiverType)
    {
        internal Location Location { get; } = location;

        internal IMethodSymbol Method { get; } = method;

        internal INamedTypeSymbol ReceiverType { get; } = receiverType;
    }
}
