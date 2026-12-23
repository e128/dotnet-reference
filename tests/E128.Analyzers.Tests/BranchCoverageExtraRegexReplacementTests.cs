using System;
using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BranchCoverageExtraRegexReplacementTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<RegexReplacementValueAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_ThrowsForNullContext()
    {
        _ = Assert.Throws<ArgumentNullException>(static () => new RegexReplacementValueAnalyzer().Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenInterpolatedValueTypeCarriesAFormatClause()
    {
        return VerifyAsync("""
            using System.Text.RegularExpressions;

            class C
            {
                string M(string text, int index)
                {
                    return Regex.Replace(text, "x", {|E128384:$"{index:D2}"|});
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenReplacementCallsAnInstanceReplaceOnAnotherType()
    {
        return VerifyAsync("""
            using System.Text.RegularExpressions;

            class Wrapper
            {
                public string Replace(string value) => value;
            }

            class C
            {
                string M(string text, string secret)
                {
                    return Regex.Replace(text, "x", {|E128384:new Wrapper().Replace(secret)|});
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenReplacementCallsAStaticReplaceOnAnotherType()
    {
        return VerifyAsync("""
            using System.Text.RegularExpressions;

            class Wrapper
            {
                public static string Replace(string value) => value;
            }

            class C
            {
                string M(string text, string secret)
                {
                    return Regex.Replace(text, "x", {|E128384:Wrapper.Replace(secret)|});
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLocalNameIsOnlySeparators()
    {
        return VerifyAsync("""
            using System.Text.RegularExpressions;

            class C
            {
                string M(string text, string secret)
                {
                    var __ = secret;
                    return Regex.Replace(text, "x", {|E128384:__|});
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFieldHasNoInitializer()
    {
        return VerifyAsync("""
            #nullable disable
            using System.Text.RegularExpressions;

            class C
            {
                private static string mask;

                string M(string text)
                {
                    return Regex.Replace(text, "x", {|E128384:mask|});
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSameLocalAppearsTwiceInAConcatenation()
    {
        return VerifyAsync("""
            using System.Text.RegularExpressions;

            class C
            {
                string M(string text, string replacementTemplate)
                {
                    var alias = replacementTemplate;
                    var value = alias + alias;
                    return Regex.Replace(text, "x", {|E128384:value|});
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenReplacementIsAnIndexerAccess()
    {
        return VerifyAsync("""
            using System.Text.RegularExpressions;

            class C
            {
                string this[int index] => "x";

                string M(string text)
                {
                    return Regex.Replace(text, "x", {|E128384:this[0]|});
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenFieldNameIsATemplateWord()
    {
        return VerifyAsync("""
            using System.Text.RegularExpressions;

            class C
            {
                private static readonly string Replacement = Make();

                static string Make() => "x";

                string M(string text)
                {
                    return Regex.Replace(text, "x", Replacement);
                }
            }
            """);
    }

}
