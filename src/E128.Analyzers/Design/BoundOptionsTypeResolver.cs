using System;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Design;

/// <summary>
///     Resolves the options type that an <c lang="csharp">OptionsBuilder&lt;T&gt;.Bind</c>,
///     <c lang="csharp">BindConfiguration</c> or <c lang="csharp">Configure&lt;T&gt;</c> call binds to configuration.
/// </summary>
internal static class BoundOptionsTypeResolver
{
    internal static INamedTypeSymbol? Resolve(
        IInvocationOperation invocation,
        INamedTypeSymbol? optionsBuilder,
        INamedTypeSymbol? configureExtensions)
    {
        var method = invocation.TargetMethod;

        if (IsBind(method.Name))
        {
            return ResolveFromBuilder(invocation, optionsBuilder);
        }

        return IsConfigure(method, configureExtensions)
            ? method.TypeArguments[0] as INamedTypeSymbol
            : null;
    }

    private static bool IsBind(string name)
    {
        return string.Equals(name, "Bind", StringComparison.Ordinal)
               || string.Equals(name, "BindConfiguration", StringComparison.Ordinal);
    }

    private static INamedTypeSymbol? ResolveFromBuilder(
        IInvocationOperation invocation,
        INamedTypeSymbol? optionsBuilder)
    {
        var receiver = invocation.TargetMethod.IsExtensionMethod && !invocation.Arguments.IsEmpty
            ? invocation.Arguments[0].Value
            : invocation.Instance;

        if (receiver?.Type is not INamedTypeSymbol builderType
            || optionsBuilder is null
            || !SymbolEqualityComparer.Default.Equals(builderType.OriginalDefinition, optionsBuilder)
            || builderType.TypeArguments.Length is not 1)
        {
            return null;
        }

        return builderType.TypeArguments[0] as INamedTypeSymbol;
    }

    private static bool IsConfigure(IMethodSymbol method, INamedTypeSymbol? configureExtensions)
    {
        return string.Equals(method.Name, "Configure", StringComparison.Ordinal)
               && configureExtensions is not null
               && SymbolEqualityComparer.Default.Equals(method.ContainingType, configureExtensions)
               && method.TypeArguments.Length is 1;
    }
}
