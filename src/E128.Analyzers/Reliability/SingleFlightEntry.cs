using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

internal sealed class SingleFlightEntry
{
    internal SingleFlightEntry(IFieldSymbol map, ExpressionSyntax key, ITypeSymbol valueType)
    {
        Map = map;
        Key = key;
        ValueType = valueType;
    }

    internal IFieldSymbol Map { get; }

    internal ExpressionSyntax Key { get; }

    internal ITypeSymbol ValueType { get; }
}
