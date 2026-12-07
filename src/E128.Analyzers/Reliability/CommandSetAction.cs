using System;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Resolves the System.CommandLine <c lang="csharp">Command.SetAction</c> overloads.
/// </summary>
internal static class CommandSetAction
{
    internal static bool IsSetAction(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        CancellationToken cancellationToken,
        out IMethodSymbol? method)
    {
        method = null;

        if (!string.Equals(InvocationNames.GetName(invocation), "SetAction", StringComparison.Ordinal))
        {
            return false;
        }

        method = semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol as IMethodSymbol;
        return method is not null
               && TypeSymbols.IsNamed(method.ContainingType, "Command", "System.CommandLine");
    }

    internal static bool TakesNonGenericTask(IMethodSymbol method)
    {
        return !method.Parameters.IsEmpty
               && method.Parameters[0].Type is INamedTypeSymbol { TypeKind: TypeKind.Delegate } delegateType
               && delegateType.DelegateInvokeMethod is { } invoke
               && TaskTypes.IsNonGenericTask(invoke.ReturnType);
    }

    internal static AnonymousFunctionExpressionSyntax? FindAnonymousFunction(
        InvocationExpressionSyntax invocation)
    {
        foreach (var argument in invocation.ArgumentList.Arguments)
        {
            if (argument.Expression is AnonymousFunctionExpressionSyntax anonymous)
            {
                return anonymous;
            }
        }

        return null;
    }
}
