using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

/// <summary>
///     Calls the backtracking scanners on pattern text. The scanners only read the string, so no
///     pattern runs as a regular expression.
/// </summary>
public sealed class GeneratedRegexBacktrackingHelpersTests
{
    [Theory]
    [Trait("Category", "CI")]
    [InlineData(".*).*.*", true)]
    [InlineData(".*).*", false)]
    [InlineData(".*(.*.*)", true)]
    [InlineData(".*.*", false)]
    public void HasThreeUnboundedDots_CountsDotsAcrossGroupsAndStrayCloseParens(string pattern, bool expected)
    {
        Assert.Equal(expected, GeneratedRegexBacktrackingHelpers.HasThreeUnboundedDots(pattern));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("(a+b?)+", true)]
    [InlineData("(a+b*)+", true)]
    [InlineData("(a+b{0,2})+", true)]
    [InlineData("(a+b)+", false)]
    [InlineData("(a+b+?)+", false)]
    [InlineData("(a+b{1,2})+", false)]
    [InlineData("(a+b{,2})+", false)]
    [InlineData("(a+b{99999999999,2})+", false)]
    [InlineData("(a+b})+", false)]
    [InlineData(@"(a+b\*)+", false)]
    public void HasOptionalLastAtomInRepeatedGroup_ReadsTheLastAtomQuantifier(string pattern, bool expected)
    {
        Assert.Equal(expected, GeneratedRegexBacktrackingHelpers.HasOptionalLastAtomInRepeatedGroup(pattern));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("(a*?b|b)+", true)]
    [InlineData("(^x|x)+", true)]
    [InlineData(@"(\dx|5)+", true)]
    [InlineData(@"(\bx|y)+", false)]
    [InlineData("(|a)+", false)]
    public void HasOverlappingAlternation_ComparesTheFirstConsumingAtoms(string pattern, bool expected)
    {
        Assert.Equal(expected, GeneratedRegexBacktrackingHelpers.HasOverlappingAlternation(pattern));
    }
}
