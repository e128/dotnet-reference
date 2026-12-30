using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class RegexMatchCountAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenOnlyTheCountIsRead()
    {
        return AnalyzerTestRunner.VerifyAsync<RegexMatchCountAnalyzer>("""
            using System.Text.RegularExpressions;

            class C
            {
                int Count(Regex regex, string input) => {|E128481:regex.Matches(input).Count|};
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheMatchesAreUsedOrTheOverloadHasAStartIndex()
    {
        return AnalyzerTestRunner.VerifyAsync<RegexMatchCountAnalyzer>("""
            using System.Text.RegularExpressions;

            class C
            {
                int Count(Regex regex, string input) => regex.Matches(input, 1).Count;
                int StaticCount(string input) => Regex.Matches(input, "[a-z]").Count;
                Match First(Regex regex, string input) => regex.Matches(input)[0];
                int Saved(Regex regex, string input)
                {
                    var matches = regex.Matches(input);
                    return matches.Count + matches[0].Length;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCompilationDoesNotHaveRegexCount()
    {
        return AnalyzerTestRunner.VerifyAsync<RegexMatchCountAnalyzer>("""
            using System.Text.RegularExpressions;

            class C
            {
                int Count(Regex regex, string input) => regex.Matches(input).Count;
            }
            """, options: new AnalyzerTestOptions { References = ReferenceAssemblies.NetStandard.NetStandard20 });
    }
}
