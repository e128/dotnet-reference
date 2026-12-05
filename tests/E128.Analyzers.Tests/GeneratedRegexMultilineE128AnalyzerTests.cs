using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class GeneratedRegexMultilineE128AnalyzerTests
{
    private const string PartialImpl = "    private static partial System.Text.RegularExpressions.Regex R() => null!;";

    [Fact]
    [Trait("Category", "CI")]
    public Task GeneratedRegex_MultilineWhitespaceEscape_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<GeneratedRegexAnalyzer>($$"""
                             using System.Text.RegularExpressions;
                             partial class C
                             {
                                 [{|E128273:GeneratedRegex(@"^\s*foo", RegexOptions.Multiline, 1000)|}]
                                 private static partial Regex R();
                                 {{PartialImpl}}
                             }
                             """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task GeneratedRegex_NamedOptions_MultilineWhitespaceEscape_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<GeneratedRegexAnalyzer>($$"""
                             using System.Text.RegularExpressions;
                             partial class C
                             {
                                 [{|E128273:GeneratedRegex(@"^\s*foo", options: RegexOptions.Multiline | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)|}]
                                 private static partial Regex R();
                                 {{PartialImpl}}
                             }
                             """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task GeneratedRegex_MultilineTabClass_NoFire()
    {
        return AnalyzerTestRunner.VerifyAsync<GeneratedRegexAnalyzer>($$"""
                             using System.Text.RegularExpressions;
                             partial class C
                             {
                                 [GeneratedRegex(@"^[ \t]*foo", RegexOptions.Multiline, 1000)]
                                 private static partial Regex R();
                                 {{PartialImpl}}
                             }
                             """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task GeneratedRegex_MultilineNonWhitespaceEscape_NoFire()
    {
        return AnalyzerTestRunner.VerifyAsync<GeneratedRegexAnalyzer>($$"""
                             using System.Text.RegularExpressions;
                             partial class C
                             {
                                 [GeneratedRegex(@"^\S+$", RegexOptions.Multiline, 1000)]
                                 private static partial Regex R();
                                 {{PartialImpl}}
                             }
                             """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task GeneratedRegex_MultilineEscapedBackslash_NoFire()
    {
        return AnalyzerTestRunner.VerifyAsync<GeneratedRegexAnalyzer>($$"""
                             using System.Text.RegularExpressions;
                             partial class C
                             {
                                 [GeneratedRegex(@"^\\s", RegexOptions.Multiline, 1000)]
                                 private static partial Regex R();
                                 {{PartialImpl}}
                             }
                             """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task GeneratedRegex_WithoutMultiline_NoFire()
    {
        return AnalyzerTestRunner.VerifyAsync<GeneratedRegexAnalyzer>($$"""
                             using System.Text.RegularExpressions;
                             partial class C
                             {
                                 [GeneratedRegex(@"^\s*foo", RegexOptions.None, 1000)]
                                 private static partial Regex R();
                                 {{PartialImpl}}
                             }
                             """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RegexCreation_MultilineWhitespaceEscape_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<GeneratedRegexAnalyzer>("""
                           using System.Text.RegularExpressions;

                           class C
                           {
                               void M()
                               {
                                   _ = {|E128273:new Regex(@"^\s*foo", RegexOptions.Multiline)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RegexCreation_NamedOptions_MultilineWhitespaceEscape_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<GeneratedRegexAnalyzer>("""
                           using System.Text.RegularExpressions;

                           class C
                           {
                               void M()
                               {
                                   _ = {|E128273:new Regex(@"^\s*foo", options: RegexOptions.Multiline)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RegexCreation_ImplicitCreation_MultilineWhitespaceEscape_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<GeneratedRegexAnalyzer>("""
                           using System.Text.RegularExpressions;

                           class C
                           {
                               void M()
                               {
                                   Regex regex = {|E128273:new(@"^\s*foo", RegexOptions.Multiline)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RegexCreation_MultilineTabClass_NoFire()
    {
        return AnalyzerTestRunner.VerifyAsync<GeneratedRegexAnalyzer>("""
                           using System.Text.RegularExpressions;

                           class C
                           {
                               void M()
                               {
                                   _ = new Regex(@"^[ \t]*foo", RegexOptions.Multiline);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RegexCreation_NonConstantPattern_NoFire()
    {
        return AnalyzerTestRunner.VerifyAsync<GeneratedRegexAnalyzer>("""
                           using System.Text.RegularExpressions;

                           class C
                           {
                               void M(string pattern)
                               {
                                   _ = new Regex(pattern, RegexOptions.Multiline);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RegexCreation_WithoutMultiline_NoFire()
    {
        return AnalyzerTestRunner.VerifyAsync<GeneratedRegexAnalyzer>("""
                           using System.Text.RegularExpressions;

                           class C
                           {
                               void M()
                               {
                                   _ = new Regex(@"^\s*foo", RegexOptions.None);
                               }
                           }
                           """);
    }
}
