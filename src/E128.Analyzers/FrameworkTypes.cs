using Microsoft.CodeAnalysis;

namespace E128.Analyzers;

internal static class FrameworkTypes
{
    internal static INamedTypeSymbol? ResolveUnique(Compilation compilation, string metadataName)
    {
        INamedTypeSymbol? found = null;
        foreach (var candidate in compilation.GetTypesByMetadataName(metadataName))
        {
            if (SymbolEqualityComparer.Default.Equals(candidate.ContainingAssembly, compilation.Assembly))
            {
                continue;
            }

            if (found is not null)
            {
                return null;
            }

            found = candidate;
        }

        return found;
    }
}
