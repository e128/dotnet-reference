using System;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Testing;

/// <summary>
///     Detects a lambda passed to an xUnit assertion that invokes and awaits the delegate.
/// </summary>
internal static class AssertionDelegates
{
    internal static bool IsThrowsAsyncArgument(
        AnonymousFunctionExpressionSyntax anonymous,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (anonymous.Parent is not ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation } })
        {
            return false;
        }

        if (semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method
            || !XunitTestHelper.IsAssertType(method.ContainingType))
        {
            return false;
        }

        return string.Equals(method.Name, "ThrowsAsync", StringComparison.Ordinal)
               || string.Equals(method.Name, "ThrowsAnyAsync", StringComparison.Ordinal);
    }
}
