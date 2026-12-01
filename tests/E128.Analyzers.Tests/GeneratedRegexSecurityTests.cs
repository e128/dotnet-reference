using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class GeneratedRegexSecurityTests
{
    private const string PartialImpl = "    private static partial System.Text.RegularExpressions.Regex DigitsOnly() => null!;";

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAlternativesShareAFirstAtom()
    {
        return AnalyzerTestRunner.VerifyAsync<GeneratedRegexAnalyzer>($$"""
                             using System.Text.RegularExpressions;
                             partial class C
                             {
                                 [{|E128264:GeneratedRegex(@"^(a|ab)+$", RegexOptions.None, 1000)|}]
                                 private static partial Regex DigitsOnly();
                                 {{PartialImpl}}
                             }
                             """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAlternativesAreExclusive()
    {
        return AnalyzerTestRunner.VerifyAsync<GeneratedRegexAnalyzer>($$"""
                             using System.Text.RegularExpressions;
                             partial class C
                             {
                                 [GeneratedRegex(@"^(a|b)+$", RegexOptions.None, 1000)]
                                 private static partial Regex DigitsOnly();
                                 {{PartialImpl}}
                             }
                             """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnEscapedParenWouldOpenAPseudoGroup()
    {
        return AnalyzerTestRunner.VerifyAsync<GeneratedRegexAnalyzer>($$"""
                             using System.Text.RegularExpressions;
                             partial class C
                             {
                                 [GeneratedRegex(@"(?:a\(b|bc)+", RegexOptions.None, 1000)]
                                 private static partial Regex DigitsOnly();
                                 {{PartialImpl}}
                             }
                             """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheGroupIsAtomic()
    {
        return AnalyzerTestRunner.VerifyAsync<GeneratedRegexAnalyzer>($$"""
                             using System.Text.RegularExpressions;
                             partial class C
                             {
                                 [GeneratedRegex(@"(?>a|ab)+", RegexOptions.None, 1000)]
                                 private static partial Regex DigitsOnly();
                                 {{PartialImpl}}
                             }
                             """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThePatternHasThreeWildcards()
    {
        return AnalyzerTestRunner.VerifyAsync<GeneratedRegexAnalyzer>($$"""
                             using System.Text.RegularExpressions;
                             partial class C
                             {
                                 [{|E128013:GeneratedRegex(@".*error.*timeout.*", RegexOptions.None, 1000)|}]
                                 private static partial Regex DigitsOnly();
                                 {{PartialImpl}}
                             }
                             """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenThePatternHasTwoWildcards()
    {
        return AnalyzerTestRunner.VerifyAsync<GeneratedRegexAnalyzer>($$"""
                             using System.Text.RegularExpressions;
                             partial class C
                             {
                                 [GeneratedRegex(@"^.*error$", RegexOptions.None, 1000)]
                                 private static partial Regex DigitsOnly();
                                 {{PartialImpl}}
                             }
                             """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheRepeatedGroupEndsInAnOptionalAtom()
    {
        return AnalyzerTestRunner.VerifyAsync<GeneratedRegexAnalyzer>($$"""
                             using System.Text.RegularExpressions;
                             partial class C
                             {
                                 [{|E128014:GeneratedRegex(@"(\w+[-.]?)+", RegexOptions.None, 1000)|}]
                                 private static partial Regex DigitsOnly();
                                 {{PartialImpl}}
                             }
                             """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheOptionalAtomHasNoInnerQuantifier()
    {
        return AnalyzerTestRunner.VerifyAsync<GeneratedRegexAnalyzer>($$"""
                             using System.Text.RegularExpressions;
                             partial class C
                             {
                                 [GeneratedRegex(@"(ab?)+", RegexOptions.None, 1000)]
                                 private static partial Regex DigitsOnly();
                                 {{PartialImpl}}
                             }
                             """);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData(@"^(?=.*\d)(?=.*[a-z])(?=.*[A-Z]).{8,}$")]
    [InlineData(@"^(?:.*\.cs|.*\.vb|.*\.fs)$")]
    [InlineData(@"^(\w+\?)+$")]
    [InlineData(@"^(?:\w+\*)+$")]
    [InlineData("^(?:&amp;|&lt;|&gt;|[^&])+$")]
    [InlineData(@"(?:\bfoo|\bbar)+")]
    public Task Silent_WhenTheBacktrackingShapeIsLinear(string pattern)
    {
        return AnalyzerTestRunner.VerifyAsync<GeneratedRegexAnalyzer>($$"""
                             using System.Text.RegularExpressions;
                             partial class C
                             {
                                 [GeneratedRegex(@"{{pattern}}", RegexOptions.None, 1000)]
                                 private static partial Regex DigitsOnly();
                                 {{PartialImpl}}
                             }
                             """);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("^(a|ab)+$")]
    [InlineData(@"(\w+)+")]
    [InlineData(".*a.*b.*c")]
    public Task Silent_WhenTheOptionsSelectTheNonBacktrackingEngine(string pattern)
    {
        return AnalyzerTestRunner.VerifyAsync<GeneratedRegexAnalyzer>($$"""
                             using System.Text.RegularExpressions;
                             partial class C
                             {
                                 [GeneratedRegex(@"{{pattern}}", RegexOptions.IgnoreCase | RegexOptions.NonBacktracking, 1000)]
                                 private static partial Regex DigitsOnly();
                                 {{PartialImpl}}
                             }
                             """);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("^(?:a?b|b)+$")]
    public Task Reports_WhenAnOptionalLeadingAtomHidesTheOverlap(string pattern)
    {
        return AnalyzerTestRunner.VerifyAsync<GeneratedRegexAnalyzer>($$"""
                             using System.Text.RegularExpressions;
                             partial class C
                             {
                                 [{|E128264:GeneratedRegex(@"{{pattern}}", RegexOptions.None, 1000)|}]
                                 private static partial Regex DigitsOnly();
                                 {{PartialImpl}}
                             }
                             """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThreeWildcardsRunInOneSequenceAfterALookahead()
    {
        return AnalyzerTestRunner.VerifyAsync<GeneratedRegexAnalyzer>($$"""
                             using System.Text.RegularExpressions;
                             partial class C
                             {
                                 [{|E128013:GeneratedRegex(@"^(?=.*x).*a.*b.*c$", RegexOptions.None, 1000)|}]
                                 private static partial Regex DigitsOnly();
                                 {{PartialImpl}}
                             }
                             """);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("^(?=.*a.*b.*c)")]
    [InlineData("^(?>.*a.*b.*c)$")]
    [InlineData("^.*a(?:x|y).*b.*c$")]
    public Task Reports_WhenThreeWildcardsShareOneGroupOrCrossANestedAlternation(string pattern)
    {
        return AnalyzerTestRunner.VerifyAsync<GeneratedRegexAnalyzer>($$"""
                             using System.Text.RegularExpressions;
                             partial class C
                             {
                                 [{|E128013:GeneratedRegex(@"{{pattern}}", RegexOptions.None, 1000)|}]
                                 private static partial Regex DigitsOnly();
                                 {{PartialImpl}}
                             }
                             """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenWhitespaceHidesTheOverlapOfTwoLiteralBranches()
    {
        return AnalyzerTestRunner.VerifyAsync<GeneratedRegexAnalyzer>($$"""
                             using System.Text.RegularExpressions;
                             partial class C
                             {
                                 [{|E128264:GeneratedRegex(@"^(?:a b|ab)+$", RegexOptions.IgnorePatternWhitespace, 1000)|}]
                                 private static partial Regex DigitsOnly();
                                 {{PartialImpl}}
                             }
                             """);
    }
}
