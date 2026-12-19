using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class IndexOfAnyLoopAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<IndexOfAnyLoopAnalyzer>(
            "using System;\n\n" + code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ReportsFirstNonWhitespaceLoop()
    {
        return VerifyAsync("""
                           class C
                           {
                               int M(string text)
                               {
                                   {|E128418:for (var i = 0; i < text.Length; i++)
                                   {
                                       if (!char.IsWhiteSpace(text[i]))
                                       {
                                           return i;
                                       }
                                   }|}
                                   return -1;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ReportsDigitRangeLoop()
    {
        return VerifyAsync("""
                           class C
                           {
                               int M(ReadOnlySpan<char> text)
                               {
                                   {|E128418:for (var i = 0; i < text.Length; i++)
                                   {
                                       if (text[i] >= '0' && text[i] <= '9')
                                       {
                                           return i;
                                       }
                                   }|}
                                   return -1;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SkipsLoopWithoutMinusOneReturn()
    {
        return VerifyAsync("""
                           class C
                           {
                               int M(string text)
                               {
                                   for (var i = 0; i < text.Length; i++)
                                   {
                                       if (!char.IsWhiteSpace(text[i]))
                                       {
                                           return i;
                                       }
                                   }
                                   return text.Length;
                               }
                           }
                           """);
    }
}
