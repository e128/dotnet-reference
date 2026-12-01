using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DynamicRegexPatternAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThePatternIsAVariable()
    {
        return AnalyzerTestRunner.VerifyAsync<DynamicRegexPatternAnalyzer>("""
                           using System.Text.RegularExpressions;

                           class C
                           {
                               bool Run(string value, string pattern)
                               {
                                   return [|Regex.IsMatch(value, pattern)|];
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenThePatternIsConstant()
    {
        return AnalyzerTestRunner.VerifyAsync<DynamicRegexPatternAnalyzer>("""
                           using System.Text.RegularExpressions;

                           class C
                           {
                               bool Run(string value)
                               {
                                   return Regex.IsMatch(value, "a+");
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCallPassesATimeout()
    {
        return AnalyzerTestRunner.VerifyAsync<DynamicRegexPatternAnalyzer>("""
                           using System;
                           using System.Text.RegularExpressions;

                           class C
                           {
                               bool Run(string value, string pattern)
                               {
                                   return Regex.IsMatch(value, pattern, RegexOptions.None, TimeSpan.FromSeconds(1));
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheOptionsCarryNonBacktracking()
    {
        return AnalyzerTestRunner.VerifyAsync<DynamicRegexPatternAnalyzer>("""
                           using System.Text.RegularExpressions;

                           class C
                           {
                               bool Run(string value, string pattern)
                               {
                                   return Regex.IsMatch(value, pattern, RegexOptions.NonBacktracking);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenThePatternIsEscaped()
    {
        return AnalyzerTestRunner.VerifyAsync<DynamicRegexPatternAnalyzer>("""
                           using System.Text.RegularExpressions;

                           class C
                           {
                               Regex Run(string term)
                               {
                                   return new Regex(Regex.Escape(term), RegexOptions.IgnoreCase);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenEveryInterpolationHoleIsEscaped()
    {
        return AnalyzerTestRunner.VerifyAsync<DynamicRegexPatternAnalyzer>("""
                           using System.Text.RegularExpressions;

                           class C
                           {
                               bool Run(string value, string word)
                               {
                                   return Regex.IsMatch(value, $@"\b{Regex.Escape(word)}\b");
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnInterpolationHoleIsNotEscaped()
    {
        return AnalyzerTestRunner.VerifyAsync<DynamicRegexPatternAnalyzer>("""
                           using System.Text.RegularExpressions;

                           class C
                           {
                               bool Run(string value, string word)
                               {
                                   return [|Regex.IsMatch(value, $@"\b{word}\b")|];
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenThePatternIsAStaticReadonlyLiteralField()
    {
        return AnalyzerTestRunner.VerifyAsync<DynamicRegexPatternAnalyzer>("""
                           using System.Text.RegularExpressions;

                           class C
                           {
                               private static readonly string Pattern = "a+b";

                               bool Run(string value)
                               {
                                   return Regex.IsMatch(value, Pattern);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThePatternIsAWritableField()
    {
        return AnalyzerTestRunner.VerifyAsync<DynamicRegexPatternAnalyzer>("""
                           using System.Text.RegularExpressions;

                           class C
                           {
                               private static string Pattern = "a+b";

                               bool Run(string value)
                               {
                                   return [|Regex.IsMatch(value, Pattern)|];
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenMatchesReceivesARuntimePattern()
    {
        return AnalyzerTestRunner.VerifyAsync<DynamicRegexPatternAnalyzer>("""
                           using System.Text.RegularExpressions;

                           class C
                           {
                               MatchCollection Run(string input, string pattern)
                               {
                                   return [|Regex.Matches(input, pattern)|];
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenCountReceivesARuntimePattern()
    {
        return AnalyzerTestRunner.VerifyAsync<DynamicRegexPatternAnalyzer>("""
                           using System.Text.RegularExpressions;

                           class C
                           {
                               int Run(string input, string pattern)
                               {
                                   return [|Regex.Count(input, pattern)|];
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheTimeoutIsRegexInfiniteMatchTimeout()
    {
        return AnalyzerTestRunner.VerifyAsync<DynamicRegexPatternAnalyzer>("""
                           using System.Text.RegularExpressions;

                           class C
                           {
                               Regex Run(string pattern)
                               {
                                   return [|new Regex(pattern, RegexOptions.None, Regex.InfiniteMatchTimeout)|];
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheTimeoutIsTimeoutInfiniteTimeSpan()
    {
        return AnalyzerTestRunner.VerifyAsync<DynamicRegexPatternAnalyzer>("""
                           using System.Text.RegularExpressions;
                           using System.Threading;

                           class C
                           {
                               bool Run(string value, string pattern)
                               {
                                   return [|Regex.IsMatch(value, pattern, RegexOptions.None, Timeout.InfiniteTimeSpan)|];
                               }
                           }
                           """);
    }
}
