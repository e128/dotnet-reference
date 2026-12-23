using System;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers;

/// <summary>
///     Reads numeric compile-time constants for analyzer comparisons: a conversion to <see cref="double" />
///     and one named zero test per contract.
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

    /// <summary>
    ///     True only for a numeric zero. A string, char, or bool constant is not a number. Each numeric
    ///     type compares with its own zero, so a NaN, an infinity, or a value outside the decimal range
    ///     never throws. An enum member arrives as its underlying integral value.
    /// </summary>
    internal static bool IsNumericZero(object? value)
    {
        return value switch
        {
            double number => number is 0d,
            float number => number is 0f,
            decimal number => number is 0m,
            _ => IsIntegralZero(value)
        };
    }

    /// <summary>
    ///     True only for a boxed <see cref="int" /> zero. A <c lang="csharp">0L</c> or <c lang="csharp">0u</c>
    ///     constant does not match. Use it where the compared API returns <see cref="int" />.
    /// </summary>
    internal static bool IsInt32Zero(object? value)
    {
        return value is 0;
    }

    /// <summary>
    ///     True when a constant equals the default value of its type: <see langword="false" />, the
    ///     <c lang="csharp">'\0'</c> character, or a numeric zero. A string constant is never a default.
    /// </summary>
    internal static bool IsDefaultValueConstant(object? value)
    {
        return value switch
        {
            bool flag => !flag,
            char character => character is '\0',
            string => false,
            IConvertible number => Convert.ToDouble(number, CultureInfo.InvariantCulture) is 0d,
            _ => false
        };
    }

    private static bool IsIntegralZero(object? value)
    {
        return value switch
        {
            byte number => number is 0,
            sbyte number => number is 0,
            short number => number is 0,
            ushort number => number is 0,
            int number => number is 0,
            uint number => number is 0,
            long number => number is 0,
            ulong number => number is 0,
            _ => false
        };
    }
}
