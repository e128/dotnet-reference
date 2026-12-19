using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class SearchResultIndexGuardWeakGuardTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAPatternGuardAdmitsTheMissValue()
    {
        return AnalyzerTestRunner.VerifyAsync<SearchResultIndexGuardAnalyzer>("""
            class C
            {
                const int Minimum = -1;

                char Negated(string text)
                {
                    var index = text.IndexOf('x');
                    return index is not 5 ? {|E128327:text[index]|} : ' ';
                }

                char Below(string text)
                {
                    var index = text.IndexOf('x');
                    return index is < 5 ? {|E128327:text[index]|} : ' ';
                }

                char NamedBound(string text)
                {
                    var index = text.IndexOf('x');
                    return index is >= Minimum ? {|E128327:text[index]|} : ' ';
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RelationalPatterns_UseTheWholeBound()
    {
        return AnalyzerTestRunner.VerifyAsync<SearchResultIndexGuardAnalyzer>("""
            class C
            {
                const int Floor = 0;

                char InclusiveMiss(string text)
                {
                    var index = text.IndexOf('x');
                    return index is >= -1 ? {|E128327:text[index]|} : ' ';
                }

                char ExclusiveMiss(string text)
                {
                    var index = text.IndexOf('x');
                    return index is > -1 ? text[index] : ' ';
                }

                char NamedBound(string text)
                {
                    var index = text.IndexOf('x');
                    return index is >= Floor ? text[index] : ' ';
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenABinaryGuardComparesDownward()
    {
        return AnalyzerTestRunner.VerifyAsync<SearchResultIndexGuardAnalyzer>("""
            class C
            {
                char Left(string text)
                {
                    var index = text.IndexOf('x');
                    return index < text.Length ? {|E128327:text[index]|} : ' ';
                }

                char Right(string text)
                {
                    var index = text.IndexOf('x');
                    return 5 > index ? {|E128327:text[index]|} : ' ';
                }
            }
            """);
    }
}
