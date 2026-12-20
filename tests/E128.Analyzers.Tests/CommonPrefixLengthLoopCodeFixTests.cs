using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class CommonPrefixLengthLoopCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<CommonPrefixLengthLoopAnalyzer, CommonPrefixLengthLoopCodeFixProvider>(
            "using System;\n\n" + source,
            "using System;\n\n" + fixedCode,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_ReplacesWhileLoopWithCommonPrefixLength()
    {
        return VerifyFixAsync(
            """
            class C
            {
                int M(ReadOnlySpan<char> left, ReadOnlySpan<char> right)
                {
                    var i = 0;
                    {|E128417:while (i < left.Length && i < right.Length && left[i] == right[i]) i++;|}
                    return i;
                }
            }
            """,
            """
            class C
            {
                int M(ReadOnlySpan<char> left, ReadOnlySpan<char> right)
                {
                    var i = 0;
                    i = MemoryExtensions.CommonPrefixLength(left, right);
                    return i;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_ConvertsStringOperandsToSpans()
    {
        return VerifyFixAsync(
            """
            class C
            {
                int M(string left, string right)
                {
                    var i = 0;
                    {|E128417:while (i < left.Length && i < right.Length && left[i] == right[i]) i++;|}
                    return i;
                }
            }
            """,
            """
            class C
            {
                int M(string left, string right)
                {
                    var i = 0;
                    i = MemoryExtensions.CommonPrefixLength(left.AsSpan(), right.AsSpan());
                    return i;
                }
            }
            """);
    }
}
