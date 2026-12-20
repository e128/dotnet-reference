using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class IndexOfAnyLoopCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<IndexOfAnyLoopAnalyzer, IndexOfAnyLoopCodeFixProvider>(
            "using System;\n\n" + source,
            "using System;\n\n" + fixedCode,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhitespaceLoop_WhenTheSearchMethodIsNotInTheReferenceAssemblies()
    {
        return CodeFixTestRunner.NoFixAsync<IndexOfAnyLoopAnalyzer, IndexOfAnyLoopCodeFixProvider>(
            """
            using System;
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
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_ReplacesDigitRangeLoopWithIndexOfAnyInRange()
    {
        return VerifyFixAsync(
            """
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
            """,
            """
            class C
            {
                int M(ReadOnlySpan<char> text)
                {
                    return text.IndexOfAnyInRange('0', '9');
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_ReplacesRangeLoopWithCharVariableBounds()
    {
        return VerifyFixAsync(
            """
            class C
            {
                int M(ReadOnlySpan<char> text, char low, char high)
                {
                    {|E128418:for (var i = 0; i < text.Length; i++)
                    {
                        if (text[i] >= low && text[i] <= high)
                        {
                            return i;
                        }
                    }|}
                    return -1;
                }
            }
            """,
            """
            class C
            {
                int M(ReadOnlySpan<char> text, char low, char high)
                {
                    return text.IndexOfAnyInRange(low, high);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_ConvertsConstantIntBoundsToChar()
    {
        return VerifyFixAsync(
            """
            class C
            {
                int M(ReadOnlySpan<char> text)
                {
                    {|E128418:for (var i = 0; i < text.Length; i++)
                    {
                        if (text[i] >= 0 && text[i] <= 9)
                        {
                            return i;
                        }
                    }|}
                    return -1;
                }
            }
            """,
            """
            class C
            {
                int M(ReadOnlySpan<char> text)
                {
                    return text.IndexOfAnyInRange((char)(0), (char)(9));
                }
            }
            """);
    }
}
