using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers;

/// <summary>
///     Shared syntax walks that stop at a nested function boundary.
/// </summary>
internal static class SyntaxBoundary
{
    /// <summary>
    ///     Returns the descendants of <paramref name="node" /> without entering a lambda or a local
    ///     function. The lambda or local function node itself is returned, but not its body.
    ///     <paramref name="includeSelf" /> also returns <paramref name="node" /> and applies the
    ///     same stop rule to it.
    /// </summary>
    internal static IEnumerable<SyntaxNode> DescendantsOutsideNestedFunctions(SyntaxNode node, bool includeSelf = false)
    {
        return includeSelf
            ? node.DescendantNodesAndSelf(IsNotNestedFunction)
            : node.DescendantNodes(IsNotNestedFunction);
    }

    /// <summary>
    ///     Counts the statements below <paramref name="node" /> without entering a lambda or a
    ///     local function. A local function statement counts as one statement.
    /// </summary>
    internal static int CountStatementsOutsideNestedFunctions(SyntaxNode node)
    {
        var count = 0;
        foreach (var descendant in DescendantsOutsideNestedFunctions(node))
        {
            if (descendant is StatementSyntax)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    ///     Returns true when <paramref name="node" /> sits inside a lambda or a local function
    ///     before the walk reaches <paramref name="boundary" />. That body runs later, so an
    ///     enclosing statement list says nothing about its execution order.
    /// </summary>
    internal static bool IsInsideNestedFunction(SyntaxNode node, SyntaxNode boundary)
    {
        for (var current = node.Parent; current is not null && current != boundary; current = current.Parent)
        {
            if (current is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)
            {
                return true;
            }
        }

        return false;
    }

    internal static ParameterSyntax? SingleLambdaParameter(AnonymousFunctionExpressionSyntax lambda)
    {
        return lambda switch
        {
            SimpleLambdaExpressionSyntax simple => simple.Parameter,
            ParenthesizedLambdaExpressionSyntax { ParameterList.Parameters.Count: 1 } parenthesized =>
                parenthesized.ParameterList.Parameters[0],
            _ => null,
        };
    }

    private static bool IsNotNestedFunction(SyntaxNode node)
    {
        return node is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax);
    }
}
