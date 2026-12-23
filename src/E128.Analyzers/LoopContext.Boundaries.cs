using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers;

/// <summary>
///     Loop membership queries that differ only in where the upward walk stops. Pick the method whose
///     boundary matches the rule: a lambda, a local function, a scope node, or the enclosing method.
///     Every method counts a node in a loop header as inside the loop.
/// </summary>
internal static partial class LoopContext
{
    /// <summary>
    ///     Returns true when a loop encloses the node in the same function body. A lambda or a local
    ///     function ends the walk, because its body runs apart from the loop.
    /// </summary>
    internal static bool IsWithinLoopInSameFunction(SyntaxNode node)
    {
        return FindLoopStatement(node, stopAtAnonymousFunctions: true) is not null;
    }

    /// <summary>
    ///     Returns true when a loop sits between the node and <paramref name="scope" />. The scope node
    ///     itself and everything above it are not searched, and no function ends the walk.
    /// </summary>
    internal static bool IsWithinLoopBeneath(SyntaxNode node, SyntaxNode scope)
    {
        for (var current = node.Parent; current is not null && current != scope; current = current.Parent)
        {
            if (GetLoopBody(current as StatementSyntax) is not null)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Returns true when a loop encloses the node, or when no method declaration encloses it, such as
    ///     a top-level statement or a constructor body. A lambda or a local function does not end the
    ///     walk. The method declaration ends it with false.
    /// </summary>
    internal static bool IsWithinLoopOrOutsideMethod(SyntaxNode node)
    {
        for (var current = node.Parent; current is not null; current = current.Parent)
        {
            if (GetLoopBody(current as StatementSyntax) is not null)
            {
                return true;
            }

            if (current is MethodDeclarationSyntax)
            {
                return false;
            }
        }

        return true;
    }
}
