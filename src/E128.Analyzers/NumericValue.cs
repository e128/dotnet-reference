using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers;

/// <summary>
///     Converts a numeric compile-time constant to <see cref="double" /> for analyzer comparisons.
/// </summary>
internal static class NumericValue
{
    internal static bool TryGetLiteralDouble(ExpressionSyntax expression, out double result)
    {
        result = 0;

        return expression is LiteralExpressionSyntax literal
               && literal.IsKind(SyntaxKind.NumericLiteralExpression)
               && literal.Token.Value is not decimal
               && TryGetDouble(literal.Token.Value, out result);
    }

    internal static bool TryGetDouble(object? value, out double result)
    {
        switch (value)
        {
            case int intValue:
                result = intValue;
                return true;
            case long longValue:
                result = longValue;
                return true;
            case double doubleValue:
                result = doubleValue;
                return true;
            case float floatValue:
                result = floatValue;
                return true;
            case short shortValue:
                result = shortValue;
                return true;
            case ushort ushortValue:
                result = ushortValue;
                return true;
            case uint uintValue:
                result = uintValue;
                return true;
            case ulong ulongValue:
                result = ulongValue;
                return true;
            case byte byteValue:
                result = byteValue;
                return true;
            case sbyte sbyteValue:
                result = sbyteValue;
                return true;
            default:
                result = 0;
                return false;
        }
    }
}
