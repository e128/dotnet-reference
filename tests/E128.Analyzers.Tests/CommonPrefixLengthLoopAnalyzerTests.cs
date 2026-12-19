using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class CommonPrefixLengthLoopAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<CommonPrefixLengthLoopAnalyzer>(
            "using System;\n\n" + code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ReportsPrefixCountWhileLoop()
    {
        return VerifyAsync("""
                           class C
                           {
                               int M(ReadOnlySpan<char> left, ReadOnlySpan<char> right)
                               {
                                   var i = 0;
                                   {|E128417:while (i < left.Length && i < right.Length && left[i] == right[i])
                                   {
                                       i++;
                                   }|}
                                   return i;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SkipsWhileLoopWithABreakBody()
    {
        return VerifyAsync("""
                           class C
                           {
                               int M(string left, string right)
                               {
                                   var i = 0;
                                   while (i < left.Length && i < right.Length && left[i] == right[i])
                                   {
                                       i++;
                                       if (i > 4)
                                       {
                                           break;
                                       }
                                   }
                                   return i;
                               }
                           }
                           """);
    }
}
