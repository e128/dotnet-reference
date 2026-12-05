using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Shared guard for the blocking-call-with-async-sibling rules. A synchronous call inside an
///     override, or an interface implementation, of a member with no async sibling has no remedy,
///     so the caller cannot make the body async.
/// </summary>
internal static class AsyncContractGuard
{
    internal static bool IsSynchronousContractBody(
        SemanticModel semanticModel,
        SyntaxNode node,
        CancellationToken cancellationToken)
    {
        return semanticModel.GetEnclosingSymbol(node.SpanStart, cancellationToken) is IMethodSymbol method
               && IsSynchronousContractMember(method);
    }

    private static bool IsSynchronousContractMember(IMethodSymbol method)
    {
        var current = method;
        while (current.MethodKind is MethodKind.AnonymousFunction or MethodKind.LocalFunction)
        {
            if (current.ContainingSymbol is not IMethodSymbol parent)
            {
                return false;
            }

            current = parent;
        }

        if (current.OverriddenMethod is { } overridden)
        {
            return !HasAsyncSibling(overridden);
        }

        var type = current.ContainingType;
        if (type is null)
        {
            return false;
        }

        foreach (var @interface in type.AllInterfaces)
        {
            foreach (var member in @interface.GetMembers(current.Name).OfType<IMethodSymbol>())
            {
                if (!SymbolEqualityComparer.Default.Equals(type.FindImplementationForInterfaceMember(member), current))
                {
                    continue;
                }

                return !HasAsyncSibling(@interface, current.Name);
            }
        }

        return false;
    }

    private static bool HasAsyncSibling(IMethodSymbol method)
    {
        return method.ContainingType is { } type && HasAsyncSibling(type, method.Name);
    }

    private static bool HasAsyncSibling(ITypeSymbol type, string name)
    {
        return type.GetMembers(name + "Async").OfType<IMethodSymbol>().Any();
    }
}
