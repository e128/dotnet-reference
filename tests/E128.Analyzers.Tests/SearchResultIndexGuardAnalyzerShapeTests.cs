using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class SearchResultIndexGuardAnalyzerShapeTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<SearchResultIndexGuardAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSubstringReceivesAnUnguardedSearchResult()
    {
        return VerifyAsync("""
                           class C
                           {
                               string M(string text)
                               {
                                   var index = text.IndexOf('x');
                                   return {|E128327:text.Substring(index)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAsSpanReceivesAnUnguardedSearchResult()
    {
        return VerifyAsync("""
                           using System;

                           class C
                           {
                               ReadOnlySpan<char> M(string text)
                               {
                                   var index = text.IndexOf('x');
                                   return {|E128327:text.AsSpan(index)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheResultFeedsACallThatIsNotASlice()
    {
        return VerifyAsync("""
                           class C
                           {
                               static void Use(int value)
                               {
                               }

                               string M(string text)
                               {
                                   var index = text.IndexOf('x');
                                   Use(index);
                                   return string.Concat(text, index);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenEarlierUsesOnlyPassOrAddTheResult()
    {
        return VerifyAsync("""
                           class C
                           {
                               static void Log(int value)
                               {
                               }

                               char M(string text)
                               {
                                   var index = text.IndexOf('x');
                                   var next = index + 1;
                                   Log(index);
                                   Log(next);
                                   return {|E128327:text[index]|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheComparisonBoundIsNotConstantOrLength()
    {
        return VerifyAsync("""
                           class Window
                           {
                               public int Start { get; init; }
                           }

                           class C
                           {
                               char M(string text, int limit, Window window)
                               {
                                   var index = text.IndexOf('x');
                                   if (index >= limit || index >= window.Start)
                                   {
                                       return ' ';
                                   }

                                   return {|E128327:text[index]|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAPositiveConstantBoundExcludesTheMissValue()
    {
        return VerifyAsync("""
                           class C
                           {
                               char M(string text)
                               {
                                   var index = text.IndexOf('x');
                                   if (index >= 1)
                                   {
                                       return text[index];
                                   }

                                   return ' ';
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheConstantBoundIsBelowTheMissValue()
    {
        return VerifyAsync("""
                           class C
                           {
                               char M(string text)
                               {
                                   var index = text.IndexOf('x');
                                   if (index >= -2)
                                   {
                                       return {|E128327:text[index]|};
                                   }

                                   return ' ';
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheSearchMethodIsNotOnAKnownCollection()
    {
        return VerifyAsync("""
                           namespace Other
                           {
                               class List
                               {
                                   public int IndexOf(object value) => -1;

                                   public char this[int index] => ' ';
                               }
                           }

                           class Plain
                           {
                               public int IndexOf(char value) => -1;

                               public char this[int index] => ' ';
                           }

                           class Wide
                           {
                               public long IndexOf(char value) => -1;

                               public char this[long index] => ' ';
                           }

                           class C
                           {
                               char M(Other.List list, Plain plain, Wide wide)
                               {
                                   var first = list.IndexOf(1);
                                   var second = plain.IndexOf('x');
                                   var third = wide.IndexOf('x');
                                   return list[first] == plain[second] ? wide[third] : ' ';
                               }
                           }
                           """);
    }
}
