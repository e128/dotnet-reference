using System;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

internal static class SingleFlightEntryCatchAnalysis
{
    private const string ConcurrentDictionaryName = "ConcurrentDictionary";

    private const string ConcurrentDictionaryNamespace = "System.Collections.Concurrent";

    private const string TryRemoveName = "TryRemove";

    internal static bool CatchRemovesEntry(
        CatchClauseSyntax catchClause,
        IFieldSymbol map,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var node in SyntaxBoundary.DescendantsOutsideNestedFunctions(catchClause.Block))
        {
            if (node is InvocationExpressionSyntax invocation
                && IsRemoveCall(invocation, map, model, cancellationToken))
            {
                return true;
            }

            if (node is AssignmentExpressionSyntax { Left: ElementAccessExpressionSyntax left }
                && SymbolEqualityComparer.Default.Equals(
                    model.GetSymbolInfo(left.Expression, cancellationToken).Symbol,
                    map))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsRemoveCall(
        InvocationExpressionSyntax invocation,
        IFieldSymbol map,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return invocation.Expression is MemberAccessExpressionSyntax access
               && model.GetSymbolInfo(invocation, cancellationToken).Symbol is IMethodSymbol method
               && TypeSymbols.IsNamed(method.ContainingType, ConcurrentDictionaryName, ConcurrentDictionaryNamespace)
               && string.Equals(method.Name, TryRemoveName, StringComparison.Ordinal)
               && SymbolEqualityComparer.Default.Equals(
                   model.GetSymbolInfo(access.Expression, cancellationToken).Symbol,
                   map);
    }

    internal static bool IsRepeatableKey(
        ExpressionSyntax key,
        CatchClauseSyntax catchClause,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var expression = ExpressionUnwrapper.Parentheses(key);
        var root = KeyRoot(expression);
        return root is not null && IsRepeatableRoot(root, catchClause, model, cancellationToken);
    }

    private static ExpressionSyntax? KeyRoot(ExpressionSyntax expression)
    {
        var current = ExpressionUnwrapper.Parentheses(expression);
        while (true)
        {
            switch (current)
            {
                case MemberAccessExpressionSyntax access:
                    current = ExpressionUnwrapper.Parentheses(access.Expression);
                    break;
                case ParenthesizedExpressionSyntax parenthesized:
                    current = ExpressionUnwrapper.Parentheses(parenthesized.Expression);
                    break;
                case IdentifierNameSyntax or LiteralExpressionSyntax or ThisExpressionSyntax:
                    return current;
                default:
                    return null;
            }
        }
    }

    private static bool IsRepeatableRoot(
        ExpressionSyntax root,
        CatchClauseSyntax catchClause,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (root is LiteralExpressionSyntax or ThisExpressionSyntax)
        {
            return true;
        }

        if (root is not IdentifierNameSyntax identifier)
        {
            return false;
        }

        var symbol = model.GetSymbolInfo(identifier, cancellationToken).Symbol;
        return IsKeySymbolInScope(symbol, catchClause, cancellationToken);
    }

    private static bool IsKeySymbolInScope(
        ISymbol? symbol,
        CatchClauseSyntax catchClause,
        CancellationToken cancellationToken)
    {
        if (symbol is IParameterSymbol or IFieldSymbol or IPropertySymbol)
        {
            return true;
        }

        if (symbol is not ILocalSymbol local)
        {
            return false;
        }

        foreach (var reference in local.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax(cancellationToken) is VariableDeclaratorSyntax declarator
                && declarator.FirstAncestorOrSelf<BlockSyntax>() is { } block
                && block.Span.Contains(catchClause.Span))
            {
                return true;
            }
        }

        return false;
    }
}
