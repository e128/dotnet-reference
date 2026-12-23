using System;
using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BranchCoverageExtraDynamicRegexPatternTests
{
    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_NullContext_Throws()
    {
        var analyzer = new DynamicRegexPatternAnalyzer();

        _ = Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheStaticFieldTypeHasAnExplicitStaticConstructor()
    {
        return AnalyzerTestRunner.VerifyAsync<DynamicRegexPatternAnalyzer>("""
                           using System.Text.RegularExpressions;

                           class C
                           {
                               private static readonly string Pattern = "a+b";

                               static C()
                               {
                               }

                               bool Run(string value)
                               {
                                   return [|Regex.IsMatch(value, Pattern)|];
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheStaticReadonlyFieldIsNotALiteral()
    {
        return AnalyzerTestRunner.VerifyAsync<DynamicRegexPatternAnalyzer>("""
                           using System.Text.RegularExpressions;

                           class C
                           {
                               private static readonly string Pattern = Make();

                               static string Make() => "a+b";

                               bool Run(string value)
                               {
                                   return [|Regex.IsMatch(value, Pattern)|];
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheReadonlyFieldIsAnInstanceField()
    {
        return AnalyzerTestRunner.VerifyAsync<DynamicRegexPatternAnalyzer>("""
                           using System.Text.RegularExpressions;

                           class C
                           {
                               private readonly string _pattern = "a+b";

                               bool Run(string value)
                               {
                                   return [|Regex.IsMatch(value, _pattern)|];
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheOptionsArgumentIsNotConstant()
    {
        return AnalyzerTestRunner.VerifyAsync<DynamicRegexPatternAnalyzer>("""
                           using System.Text.RegularExpressions;

                           class C
                           {
                               bool Run(string value, string pattern, RegexOptions options)
                               {
                                   return [|Regex.IsMatch(value, pattern, options)|];
                               }
                           }
                           """);
    }
}
