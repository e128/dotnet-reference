using System;
using Microsoft.CodeAnalysis;

namespace E128.Analyzers;

/// <summary>
///     Type queries for the task types that carry an asynchronous result.
/// </summary>
internal static class TaskTypes
{
    /// <summary>
    ///     Returns true for <c lang="csharp">Task</c> and <c lang="csharp">ValueTask</c>, including
    ///     their generic forms. A null or non-named type returns false.
    /// </summary>
    internal static bool IsTaskOrValueTask(ITypeSymbol? type)
    {
        return type is INamedTypeSymbol { ContainingType: null } named
               && (string.Equals(named.Name, "Task", StringComparison.Ordinal)
                   || string.Equals(named.Name, "ValueTask", StringComparison.Ordinal))
               && Namespaces.Equals(named.ContainingNamespace, "System.Threading.Tasks");
    }

    /// <summary>
    ///     Returns true for <c lang="csharp">Task</c> and <c lang="csharp">Task&lt;TResult&gt;</c>. The
    ///     match uses the name and namespace.
    /// </summary>
    internal static bool IsTaskOrTaskOfT(ITypeSymbol? type)
    {
        return TypeSymbols.IsNamed(type, "Task", "System.Threading.Tasks");
    }

    /// <summary>
    ///     Returns true for the non-generic <c lang="csharp">Task</c>.
    /// </summary>
    internal static bool IsNonGenericTask(ITypeSymbol? type)
    {
        return type is INamedTypeSymbol { Arity: 0 } named
               && string.Equals(named.Name, "Task", StringComparison.Ordinal)
               && Namespaces.Equals(named.ContainingNamespace, "System.Threading.Tasks");
    }

    /// <summary>
    ///     Returns true for the generic <c lang="csharp">Task&lt;TResult&gt;</c>.
    /// </summary>
    internal static bool IsGenericTask(ITypeSymbol? type)
    {
        return type is INamedTypeSymbol { Arity: 1 } named
               && string.Equals(named.Name, "Task", StringComparison.Ordinal)
               && Namespaces.Equals(named.ContainingNamespace, "System.Threading.Tasks");
    }
}
