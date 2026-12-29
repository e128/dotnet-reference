using System;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers;

/// <summary>
///     Identifies member references that do not evaluate the member.
/// </summary>
internal static class NameofChecks
{
    /// <summary>
    ///     Returns true when <paramref name="node" /> appears in a <see langword="nameof" /> operator.
    ///     The semantic model distinguishes the operator from a method with the same name.
    /// </summary>
    internal static bool IsInsideNameof(SyntaxNode node, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        foreach (var ancestor in node.Ancestors())
        {
            if (ancestor is InvocationExpressionSyntax { Expression: IdentifierNameSyntax name } invocation
                && string.Equals(name.Identifier.ValueText, "nameof", StringComparison.Ordinal)
                && semanticModel.GetOperation(invocation, cancellationToken) is INameOfOperation)
            {
                return true;
            }
        }

        return false;
    }
}
