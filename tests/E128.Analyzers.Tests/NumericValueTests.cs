using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class NumericValueTests
{
    [Fact]
    [Trait("Category", "CI")]
    public void TryGetDouble_AcceptsEverySupportedNumericType()
    {
        Assert.True(NumericValue.TryGetDouble(1, out var intValue));
        Assert.Equal(1d, intValue);

        Assert.True(NumericValue.TryGetDouble(2L, out var longValue));
        Assert.Equal(2d, longValue);

        Assert.True(NumericValue.TryGetDouble(3.5d, out var doubleValue));
        Assert.Equal(3.5d, doubleValue);

        Assert.True(NumericValue.TryGetDouble(4.5f, out var floatValue));
        Assert.Equal(4.5d, floatValue);

        Assert.True(NumericValue.TryGetDouble((short)5, out var shortValue));
        Assert.Equal(5d, shortValue);

        Assert.True(NumericValue.TryGetDouble((ushort)6, out var ushortValue));
        Assert.Equal(6d, ushortValue);

        Assert.True(NumericValue.TryGetDouble(7u, out var uintValue));
        Assert.Equal(7d, uintValue);

        Assert.True(NumericValue.TryGetDouble(8ul, out var ulongValue));
        Assert.Equal(8d, ulongValue);

        Assert.True(NumericValue.TryGetDouble((byte)9, out var byteValue));
        Assert.Equal(9d, byteValue);

        Assert.True(NumericValue.TryGetDouble((sbyte)-10, out var sbyteValue));
        Assert.Equal(-10d, sbyteValue);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData(null)]
    [InlineData("1")]
    [InlineData('a')]
    [InlineData(true)]
    public void TryGetDouble_RejectsNonNumericConstants(object? value)
    {
        Assert.False(NumericValue.TryGetDouble(value, out var result));
        Assert.Equal(0d, result);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void TryGetDouble_RejectsDecimalValues()
    {
        Assert.False(NumericValue.TryGetDouble(1m, out var result));
        Assert.Equal(0d, result);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("1", 1d)]
    [InlineData("2L", 2d)]
    [InlineData("3.5", 3.5d)]
    [InlineData("4.5f", 4.5d)]
    public void TryGetLiteralDouble_ReadsNumericLiterals(string text, double expected)
    {
        var expression = SyntaxFactory.ParseExpression(text);

        Assert.True(NumericValue.TryGetLiteralDouble(expression, out var result));
        Assert.Equal(expected, result);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("1m")]
    [InlineData("\"1\"")]
    [InlineData("true")]
    [InlineData("value")]
    [InlineData("(1)")]
    public void TryGetLiteralDouble_RejectsNonNumericOrNonLiteralExpressions(string text)
    {
        var expression = SyntaxFactory.ParseExpression(text);

        Assert.False(NumericValue.TryGetLiteralDouble(expression, out var result));
        Assert.Equal(0d, result);
    }

    public static TheoryData<object?, bool, bool, bool> ZeroContracts => new()
    {
        { 0, true, true, true },
        { 0L, true, false, true },
        { 0u, true, false, true },
        { (byte)0, true, false, true },
        { 0d, true, false, true },
        { -0d, true, false, true },
        { 0f, true, false, true },
        { 0m, true, false, true },
        { 1, false, false, false },
        { 1e-30d, false, false, false },
        { double.NaN, false, false, false },
        { double.PositiveInfinity, false, false, false },
        { false, false, false, true },
        { true, false, false, false },
        { '\0', false, false, true },
        { 'a', false, false, false },
        { "0", false, false, false },
        { null, false, false, false }
    };

    [Theory]
    [Trait("Category", "CI")]
    [MemberData(nameof(ZeroContracts))]
    public void ZeroTests_KeepTheirNamedContracts(object? value, bool numericZero, bool int32Zero, bool defaultValue)
    {
        Assert.Equal(numericZero, NumericValue.IsNumericZero(value));
        Assert.Equal(int32Zero, NumericValue.IsInt32Zero(value));
        Assert.Equal(defaultValue, NumericValue.IsDefaultValueConstant(value));
    }
}
