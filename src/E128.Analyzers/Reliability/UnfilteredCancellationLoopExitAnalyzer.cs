using System;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Reports a cancellation catch clause without a <see langword="when" /> filter. Inside a loop, a catch
///     body that leaves the loop with <see langword="break" />, <see langword="continue" />, or
///     <see langword="return" /> turns a caller cancellation into a timeout. Outside a loop, a catch in a
///     token-taking member turns a caller cancellation into a fallback unless it rethrows or checks the
///     caller token.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnfilteredCancellationLoopExitAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128368";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Unfiltered cancellation catch swallows caller cancellation",
        "A cancellation catch without a filter does not check the caller token; handle the caller token or rethrow",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(Analyze, SyntaxKind.CatchClause);
    }

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        var catchClause = (CatchClauseSyntax)context.Node;

        if (catchClause.Filter is not null || catchClause.Declaration is not { } declaration)
        {
            return;
        }

        var caught = context.SemanticModel.GetTypeInfo(declaration.Type, context.CancellationToken).Type;
        if (!IsCancellationException(caught))
        {
            return;
        }

        var report = IsInsideLoop(catchClause)
            ? ExitsWithoutRethrow(catchClause)
            : SwallowsCallerCancellation(context, catchClause);

        if (!report)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, catchClause.CatchKeyword.GetLocation()));
    }

    private static bool SwallowsCallerCancellation(
        SyntaxNodeAnalysisContext context,
        CatchClauseSyntax catchClause)
    {
        var callerTokens = GetCallerTokens(catchClause, context.SemanticModel, context.CancellationToken);
        if (callerTokens.IsEmpty)
        {
            return false;
        }

        if (PropagatesCancellation(catchClause, callerTokens, context.SemanticModel, context.CancellationToken))
        {
            return false;
        }

        return !HasEarlierCallerFilter(catchClause, callerTokens, context.SemanticModel, context.CancellationToken);
    }

    private static ImmutableArray<IParameterSymbol> GetCallerTokens(
        SyntaxNode node,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var builder = ImmutableArray.CreateBuilder<IParameterSymbol>();

        for (var current = node.Parent; current is not null and not TypeDeclarationSyntax; current = current.Parent)
        {
            var symbol = current switch
            {
                LocalFunctionStatementSyntax localFunction => semanticModel.GetDeclaredSymbol(localFunction, cancellationToken),
                BaseMethodDeclarationSyntax method => semanticModel.GetDeclaredSymbol(method, cancellationToken),
                AccessorDeclarationSyntax accessor => semanticModel.GetDeclaredSymbol(accessor, cancellationToken),
                _ => null
            };

            if (symbol is IMethodSymbol methodSymbol)
            {
                AddCallerTokens(methodSymbol, builder);
            }
        }

        return builder.ToImmutable();
    }

    private static void AddCallerTokens(IMethodSymbol method, ImmutableArray<IParameterSymbol>.Builder builder)
    {
        foreach (var parameter in method.Parameters)
        {
            if (TypeSymbols.IsNamed(
                    TypeSymbols.UnwrapNullable(parameter.Type),
                    "CancellationToken",
                    "System.Threading"))
            {
                builder.Add(parameter);
            }
        }
    }

    private static bool PropagatesCancellation(
        CatchClauseSyntax catchClause,
        ImmutableArray<IParameterSymbol> callerTokens,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        foreach (var node in catchClause.Block.DescendantNodes(
                     static child => child is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)))
        {
            if (node is ThrowStatementSyntax)
            {
                return true;
            }

            if (node is InvocationExpressionSyntax invocation
                && IsCallerThrowIfCancellationRequested(invocation, callerTokens, semanticModel, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsCallerThrowIfCancellationRequested(
        InvocationExpressionSyntax invocation,
        ImmutableArray<IParameterSymbol> callerTokens,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method
            || !string.Equals(method.Name, "ThrowIfCancellationRequested", StringComparison.Ordinal)
            || !TypeSymbols.IsNamed(method.ContainingType, "CancellationToken", "System.Threading"))
        {
            return false;
        }

        if (invocation.Expression is not MemberAccessExpressionSyntax memberAccess)
        {
            return false;
        }

        return semanticModel.GetSymbolInfo(memberAccess.Expression, cancellationToken).Symbol is IParameterSymbol receiver
               && ContainsToken(callerTokens, receiver);
    }

    private static bool HasEarlierCallerFilter(
        CatchClauseSyntax catchClause,
        ImmutableArray<IParameterSymbol> callerTokens,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (catchClause.Parent is not TryStatementSyntax tryStatement)
        {
            return false;
        }

        foreach (var earlier in tryStatement.Catches)
        {
            if (ReferenceEquals(earlier, catchClause))
            {
                return false;
            }

            if (earlier.Filter is { FilterExpression: { } filter }
                && CatchesCancellation(earlier, semanticModel, cancellationToken)
                && FilterChecksCallerCancellation(filter, callerTokens, semanticModel, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool CatchesCancellation(
        CatchClauseSyntax catchClause,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (catchClause.Declaration is not { } declaration)
        {
            return true;
        }

        var type = semanticModel.GetTypeInfo(declaration.Type, cancellationToken).Type;
        return IsCancellationException(type)
               || TypeSymbols.IsNamed(type, "Exception", "System")
               || TypeSymbols.IsNamed(type, "SystemException", "System");
    }

    private static bool FilterChecksCallerCancellation(
        ExpressionSyntax filter,
        ImmutableArray<IParameterSymbol> callerTokens,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        foreach (var node in filter.DescendantNodesAndSelf())
        {
            if (node is MemberAccessExpressionSyntax memberAccess
                && IsCallerCancellationProperty(memberAccess, callerTokens, semanticModel, cancellationToken)
                && !IsNegated(memberAccess))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsCallerCancellationProperty(
        MemberAccessExpressionSyntax memberAccess,
        ImmutableArray<IParameterSymbol> callerTokens,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(memberAccess.Name.Identifier.ValueText, "IsCancellationRequested", StringComparison.Ordinal)
            || semanticModel.GetSymbolInfo(memberAccess, cancellationToken).Symbol is not IPropertySymbol property
            || !TypeSymbols.IsNamed(property.ContainingType, "CancellationToken", "System.Threading"))
        {
            return false;
        }

        return semanticModel.GetSymbolInfo(memberAccess.Expression, cancellationToken).Symbol is IParameterSymbol receiver
               && ContainsToken(callerTokens, receiver);
    }

    private static bool IsNegated(ExpressionSyntax expression)
    {
        var parent = expression.Parent;
        while (parent is ParenthesizedExpressionSyntax)
        {
            parent = parent.Parent;
        }

        return parent is PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalNotExpression };
    }

    private static bool ContainsToken(ImmutableArray<IParameterSymbol> callerTokens, IParameterSymbol receiver)
    {
        foreach (var token in callerTokens)
        {
            if (SymbolEqualityComparer.Default.Equals(token, receiver))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsCancellationException(ITypeSymbol? type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (TypeSymbols.IsNamed(current, "OperationCanceledException", "System"))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsInsideLoop(SyntaxNode node)
    {
        for (var current = node.Parent; current is not null; current = current.Parent)
        {
            if (current is ForStatementSyntax or CommonForEachStatementSyntax or WhileStatementSyntax or DoStatementSyntax)
            {
                return true;
            }

            if (current is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax or MemberDeclarationSyntax)
            {
                return false;
            }
        }

        return false;
    }

    private static bool ExitsWithoutRethrow(CatchClauseSyntax catchClause)
    {
        var exits = false;
        foreach (var node in catchClause.Block.DescendantNodes(
                     static child => child is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)))
        {
            if (node is ThrowStatementSyntax { Expression: null })
            {
                return false;
            }

            if (node is ReturnStatementSyntax
                || (node is BreakStatementSyntax or ContinueStatementSyntax
                    && TargetsEnclosingLoop(node, catchClause)))
            {
                exits = true;
            }
        }

        return exits;
    }

    private static bool TargetsEnclosingLoop(SyntaxNode jump, CatchClauseSyntax catchClause)
    {
        var isBreak = jump is BreakStatementSyntax;
        for (var current = jump.Parent; current is not null && current != catchClause; current = current.Parent)
        {
            if (current is ForStatementSyntax or CommonForEachStatementSyntax or WhileStatementSyntax or DoStatementSyntax
                || (isBreak && current is SwitchStatementSyntax))
            {
                return false;
            }
        }

        return true;
    }
}
