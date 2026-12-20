using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

/// <summary>
///     Calls the shared regex span readers on pattern text. The readers only scan the string, so
///     no pattern runs as a regular expression.
/// </summary>
public sealed class GeneratedRegexHelpersSpanReaderTests
{
    [Theory]
    [Trait("Category", "CI")]
    [InlineData("(", 0, -1)]
    [InlineData("(a)", 0, 1)]
    [InlineData("(?", 0, -1)]
    [InlineData("(?:a)", 0, 3)]
    [InlineData("(?<name>a)", 0, -1)]
    public void GroupBodyStart_ReturnsTheFirstBodyIndexOrMinusOne(string pattern, int openIndex, int expected)
    {
        Assert.Equal(expected, GeneratedRegexHelpers.GroupBodyStart(pattern, openIndex));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("ab", 1, 1, false, 1, -1)]
    [InlineData(@"a\", 1, 2, false, 1, -1)]
    [InlineData("[ab]", 0, 2, false, 0, -1)]
    [InlineData("[ab", 0, 3, false, 0, -1)]
    [InlineData("(a)", 0, 3, false, 0, -1)]
    [InlineData(@"\d+", 0, 3, true, 0, 2)]
    [InlineData("[ab]+", 0, 5, true, 0, 4)]
    [InlineData("a+", 0, 2, true, 0, 1)]
    public void TryReadFirstAtomSpan_StopsAtTheLimit(
        string pattern,
        int bodyStart,
        int limit,
        bool expectedResult,
        int expectedStart,
        int expectedEnd)
    {
        var result = GeneratedRegexHelpers.TryReadFirstAtomSpan(pattern, bodyStart, limit, out var start, out var end);

        Assert.Equal(expectedResult, result);
        Assert.Equal(expectedStart, start);
        Assert.Equal(expectedEnd, end);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData(@"([\t]+[\t])+", true)]
    [InlineData(@"([\n]+[\n])+", true)]
    [InlineData(@"([\r]+[\r])+", true)]
    [InlineData(@"([\t]+[\n])+", false)]
    [InlineData("(a+(b))+", true)]
    [InlineData(@"(a+\))+", false)]
    public void HasNestedQuantifier_ComparesTheFirstAndLastAtomOfTheBody(string pattern, bool expected)
    {
        Assert.Equal(expected, GeneratedRegexHelpers.HasNestedQuantifier(pattern));
    }
}
