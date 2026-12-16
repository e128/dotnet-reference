using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace E128.Analyzers;

internal static class TypeHierarchy
{

    internal static bool DerivesFrom(ITypeSymbol? type, INamedTypeSymbol? baseType)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current, baseType))
            {
                return true;
            }
        }

        return false;
    }

    internal static bool DerivesFromAny(ITypeSymbol? type, ImmutableArray<INamedTypeSymbol> candidates)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (Contains(candidates, current))
            {
                return true;
            }
        }

        return false;
    }

    internal static bool IsConstructedFrom(ITypeSymbol? type, INamedTypeSymbol? definition)
    {
        return definition is not null
            && type is INamedTypeSymbol { IsGenericType: true } named
            && SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, definition);
    }

    internal static bool Contains(ImmutableArray<INamedTypeSymbol> candidates, ITypeSymbol? type)
    {
        foreach (var candidate in candidates)
        {
            if (SymbolEqualityComparer.Default.Equals(candidate, type))
            {
                return true;
            }
        }

        return false;
    }
}
