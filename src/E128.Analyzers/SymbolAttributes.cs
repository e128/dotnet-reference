using Microsoft.CodeAnalysis;

namespace E128.Analyzers;

internal static class SymbolAttributes
{
    /// <summary>
    ///     Returns true when <paramref name="symbol" /> carries an attribute of exactly the
    ///     <paramref name="attributeType" /> class. A null attribute type matches nothing.
    /// </summary>
    internal static bool Has(ISymbol symbol, INamedTypeSymbol? attributeType)
    {
        if (attributeType is null)
        {
            return false;
        }

        foreach (var attribute in symbol.GetAttributes())
        {
            if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, attributeType))
            {
                return true;
            }
        }

        return false;
    }
}
