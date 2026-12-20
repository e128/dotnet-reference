using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class IndexOfAnyLoopBranchCoverageTests
{
    private const string SourceReceiverIsNotACharSequence =
            """
            class C
            {
                sealed class Chars
                {
                    public int Length => 0;

                    public char this[int index] => 'a';
                }

                int IntArray(int[] values)
                {
                    for (var i = 0; i < values.Length; i++)
                    {
                        if (values[i] >= 0 && values[i] <= 9)
                        {
                            return i;
                        }
                    }

                    return -1;
                }

                int IntSpan(Span<int> values)
                {
                    for (var i = 0; i < values.Length; i++)
                    {
                        if (values[i] >= 0 && values[i] <= 9)
                        {
                            return i;
                        }
                    }

                    return -1;
                }

                int CustomRange(Chars items)
                {
                    for (var i = 0; i < items.Length; i++)
                    {
                        if (items[i] >= '0' && items[i] <= '9')
                        {
                            return i;
                        }
                    }

                    return -1;
                }

                int CustomWhitespace(Chars items)
                {
                    for (var i = 0; i < items.Length; i++)
                    {
                        if (!char.IsWhiteSpace(items[i]))
                        {
                            return i;
                        }
                    }

                    return -1;
                }
            }
            """;

    private const string SourceRangeConditionIsMalformed =
            """
            class C
            {
                int OrInsteadOfAnd(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (text[i] >= '0' || text[i] <= '9')
                        {
                            return i;
                        }
                    }

                    return -1;
                }

                int ExclusiveLow(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (text[i] > '0' && text[i] <= '9')
                        {
                            return i;
                        }
                    }

                    return -1;
                }

                int ExclusiveHigh(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (text[i] >= '0' && text[i] < '9')
                        {
                            return i;
                        }
                    }

                    return -1;
                }

                int InvocationLeft(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (char.IsDigit(text[i]) && text[i] <= '9')
                        {
                            return i;
                        }
                    }

                    return -1;
                }

                int InvocationRight(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (text[i] >= '0' && char.IsDigit(text[i]))
                        {
                            return i;
                        }
                    }

                    return -1;
                }

                int NonElementLeft(string text, char limit)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (limit >= '0' && text[i] <= '9')
                        {
                            return i;
                        }
                    }

                    return -1;
                }

                int NonElementRight(string text, char limit)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (text[i] >= '0' && limit <= '9')
                        {
                            return i;
                        }
                    }

                    return -1;
                }

                int ComputedIndex(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (text[i + 1] >= '0' && text[i + 1] <= '9')
                        {
                            return i;
                        }
                    }

                    return -1;
                }

                int OtherIndex(string text, int j)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (text[j] >= '0' && text[j] <= '9')
                        {
                            return i;
                        }
                    }

                    return -1;
                }

                int TwoDimensional(char[,] grid)
                {
                    for (var i = 0; i < grid.Length; i++)
                    {
                        if (grid[i, 0] >= 'a' && grid[i, 0] <= 'z')
                        {
                            return i;
                        }
                    }

                    return -1;
                }

                int OtherReceiver(string text, string other)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (other[i] >= '0' && other[i] <= '9')
                        {
                            return i;
                        }
                    }

                    return -1;
                }
            }
            """;

    private const string SourceIsPatternIsNotARange =
            """
            class C
            {
                int NotPatterns(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (text[i] is not 'a' and not 'b')
                        {
                            return i;
                        }
                    }

                    return -1;
                }

                int OrPattern(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (text[i] is 'a' or 'b')
                        {
                            return i;
                        }
                    }

                    return -1;
                }

                int SingleConstant(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (text[i] is 'a')
                        {
                            return i;
                        }
                    }

                    return -1;
                }

                int ConstantThenNot(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (text[i] is 'a' and not 'b')
                        {
                            return i;
                        }
                    }

                    return -1;
                }

                int NonElementSubject(string text, char limit)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (limit is not 'a' and not 'b')
                        {
                            return i;
                        }
                    }

                    return -1;
                }
            }
            """;

    private const string SourceWhitespaceConditionIsNotTheIndexedNegation =
            """
            class C
            {
                static bool IsWhiteSpace(char value) => value is ' ';

                static char Mirror(char value) => value;

                int NestedArgument(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (!char.IsWhiteSpace(Mirror(text[i])))
                        {
                            return i;
                        }
                    }

                    return -1;
                }

                int NestedIndex(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (!char.IsWhiteSpace(text[text[i]]))
                        {
                            return i;
                        }
                    }

                    return -1;
                }

                int UnindexedCall(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (!char.IsWhiteSpace(text, i))
                        {
                            return i;
                        }
                    }

                    return -1;
                }

                int ConstantArgument(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (!char.IsWhiteSpace(' '))
                        {
                            return i;
                        }
                    }

                    return -1;
                }

                int ComputedIndex(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (!char.IsWhiteSpace(text[i + 1]))
                        {
                            return i;
                        }
                    }

                    return -1;
                }

                int OtherIndex(string text, int j)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (!char.IsWhiteSpace(text[j]))
                        {
                            return i;
                        }
                    }

                    return -1;
                }

                int OtherReceiver(string text, string other)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (!char.IsWhiteSpace(other[i]))
                        {
                            return i;
                        }
                    }

                    return -1;
                }

                int NotNegated(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (char.IsWhiteSpace(text[i]))
                        {
                            return i;
                        }
                    }

                    return -1;
                }

                int OtherCharMethod(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (!char.IsDigit(text[i]))
                        {
                            return i;
                        }
                    }

                    return -1;
                }

                int ParenthesizedNegation(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (!(text[i] == ' '))
                        {
                            return i;
                        }
                    }

                    return -1;
                }

                int LocalIsWhiteSpace(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (!IsWhiteSpace(text[i]))
                        {
                            return i;
                        }
                    }

                    return -1;
                }
            }
            """;

    private const string SourceLoopSurroundingsAreRejected =
            """
            class C
            {
                int NestedInUnbracedIf(string text, bool flag)
                {
                    if (flag)
                        for (var i = 0; i < text.Length; i++)
                        {
                            if (!char.IsWhiteSpace(text[i]))
                            {
                                return i;
                            }
                        }

                    return -1;
                }

                void LastStatement(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (!char.IsWhiteSpace(text[i]))
                        {
                            return;
                        }
                    }
                }

                int WrongSentinel(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (!char.IsWhiteSpace(text[i]))
                        {
                            return i;
                        }
                    }

                    return -2;
                }

                int NonLiteralSentinel(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (!char.IsWhiteSpace(text[i]))
                        {
                            return i;
                        }
                    }

                    return -text.Length;
                }

                int PositiveSentinel(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (!char.IsWhiteSpace(text[i]))
                        {
                            return i;
                        }
                    }

                    return 1;
                }

                int NonZeroStart(string text)
                {
                    for (var i = 1; i < text.Length; i++)
                    {
                        if (!char.IsWhiteSpace(text[i]))
                        {
                            return i;
                        }
                    }

                    return -1;
                }
            }
            """;

    private const string SourceLoopBodyIsNotASingleIfReturningTheIndex =
            """
            class C
            {
                int WithElse(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (!char.IsWhiteSpace(text[i]))
                        {
                            return i;
                        }
                        else
                        {
                            Console.WriteLine(i);
                        }
                    }

                    return -1;
                }

                int TwoStatementBody(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        Console.WriteLine(i);
                        if (!char.IsWhiteSpace(text[i]))
                        {
                            return i;
                        }
                    }

                    return -1;
                }

                int SingleNonIfStatement(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        Console.WriteLine(i);
                    }

                    return -1;
                }

                int UnbracedNonIfBody(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                        Console.WriteLine(i);

                    return -1;
                }

                int ReturnsOffsetIndex(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (!char.IsWhiteSpace(text[i]))
                        {
                            return i + 1;
                        }
                    }

                    return -1;
                }

                int ReturnsOtherVariable(string text, int j)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (!char.IsWhiteSpace(text[i]))
                        {
                            return j;
                        }
                    }

                    return -1;
                }

                int IfBodyHasTwoStatements(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (!char.IsWhiteSpace(text[i]))
                        {
                            Console.WriteLine(i);
                            return i;
                        }
                    }

                    return -1;
                }

                int IfBodyIsNotReturn(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (!char.IsWhiteSpace(text[i]))
                        {
                            Console.WriteLine(i);
                        }
                    }

                    return -1;
                }

                int UnbracedIfBodyIsNotReturn(string text)
                {
                    for (var i = 0; i < text.Length; i++)
                        if (!char.IsWhiteSpace(text[i]))
                            Console.WriteLine(i);

                    return -1;
                }
            }
            """;

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<IndexOfAnyLoopAnalyzer>("using System;\n\n" + code);
    }

    private static Task VerifyFixAsync(string source, string fixedCode, CodeFixTestOptions? options = null)
    {
        return CodeFixTestRunner.RunAsync<IndexOfAnyLoopAnalyzer, IndexOfAnyLoopCodeFixProvider>(
            "using System;\n\n" + source,
            "using System;\n\n" + fixedCode,
            options: options ?? CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Analyzer_ReportsRangeLoop_WhenReceiverIsCharArrayOrCharSpan()
    {
        return VerifyAsync(
            """
            class C
            {
                int OverArray(char[] values)
                {
                    {|E128418:for (var i = 0; i < values.Length; i++)
                    {
                        if (values[i] >= 'a' && values[i] <= 'z')
                        {
                            return i;
                        }
                    }|}
                    return -1;
                }

                int OverSpan(Span<char> values)
                {
                    {|E128418:for (var i = 0; i < values.Length; i++)
                    {
                        if (values[i] >= 'a' && values[i] <= 'z')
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
    public Task Analyzer_ReportsRangeLoop_WhenLoopAndIfBodiesHaveNoBraces()
    {
        return VerifyAsync(
            """
            class C
            {
                int Unbraced(string text)
                {
                    {|E128418:for (var i = 0; i < text.Length; i++)
                        if (text[i] >= '0' && text[i] <= '9')
                            return i;|}
                    return -1;
                }

                int BracedLoopUnbracedIf(string text)
                {
                    {|E128418:for (var i = 0; i < text.Length; i++)
                    {
                        if (text[i] >= '0' && text[i] <= '9')
                            return i;
                    }|}
                    return -1;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Analyzer_Silent_WhenReceiverIsNotACharSequence()
    {
        return VerifyAsync(SourceReceiverIsNotACharSequence);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Analyzer_Silent_WhenRangeConditionIsMalformed()
    {
        return VerifyAsync(SourceRangeConditionIsMalformed);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Analyzer_IsSilent_WhenTheComparisonsReadDifferentSequences()
    {
        return VerifyAsync(
            """
            class C
            {
                int M(string left, string right)
                {
                    for (var i = 0; i < left.Length; i++)
                    {
                        if (left[i] >= 'a' && right[i] <= 'z')
                        {
                            return i;
                        }
                    }
                    return -1;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Analyzer_ReportsRangeLoop_WhenConditionUsesRelationalPatterns()
    {
        return VerifyAsync(
            """
            class C
            {
                int FirstDigit(string text)
                {
                    {|E128418:for (var i = 0; i < text.Length; i++)
                    {
                        if (text[i] is >= '0' and <= '9')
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
    public Task Analyzer_Silent_WhenIsPatternIsNotARange()
    {
        return VerifyAsync(SourceIsPatternIsNotARange);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Analyzer_Silent_WhenWhitespaceConditionIsNotTheIndexedNegation()
    {
        return VerifyAsync(SourceWhitespaceConditionIsNotTheIndexedNegation);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Analyzer_Silent_WhenLoopSurroundingsAreRejected()
    {
        return VerifyAsync(SourceLoopSurroundingsAreRejected);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Analyzer_Silent_WhenLoopBodyIsNotASingleIfReturningTheIndex()
    {
        return VerifyAsync(SourceLoopBodyIsNotASingleIfReturningTheIndex);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReplacesRangeLoopOverString_WhenReceiverNeedsAsSpan()
    {
        return VerifyFixAsync(
            """
            class C
            {
                int M(string text)
                {
                    {|E128418:for (var i = 0; i < text.Length; i++)
                    {
                        if (text[i] >= 'a' && text[i] <= 'z')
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
                int M(string text)
                {
                    return text.AsSpan().IndexOfAnyInRange('a', 'z');
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReplacesRangeLoopOverArray_WhenReceiverNeedsAsSpan()
    {
        return VerifyFixAsync(
            """
            class C
            {
                int M(char[] values)
                {
                    {|E128418:for (var i = 0; i < values.Length; i++)
                    {
                        if (values[i] >= 'a' && values[i] <= 'z')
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
                int M(char[] values)
                {
                    return values.AsSpan().IndexOfAnyInRange('a', 'z');
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReplacesWhitespaceLoop_WhenTheSearchMethodExists()
    {
        return VerifyFixAsync(
            """
            namespace System
            {
                internal static class MemoryExtensions
                {
                    public static int IndexOfAnyExceptWhiteSpace(this ReadOnlySpan<char> span) => 0;
                }
            }

            class C
            {
                int M(ReadOnlySpan<char> text)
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
            """
            namespace System
            {
                internal static class MemoryExtensions
                {
                    public static int IndexOfAnyExceptWhiteSpace(this ReadOnlySpan<char> span) => 0;
                }
            }

            class C
            {
                int M(ReadOnlySpan<char> text)
                {
                    return text.IndexOfAnyExceptWhiteSpace();
                }
            }
            """,
            CodeFixTestRunner.StrictWarnings with { SuppressedDiagnosticIds = ["CS0436"] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_NoFix_WhenTheSearchMemberIsNotAMethod()
    {
        return CodeFixTestRunner.NoFixAsync<IndexOfAnyLoopAnalyzer, IndexOfAnyLoopCodeFixProvider>(
            """
            using System;

            namespace System
            {
                internal static class MemoryExtensions
                {
                    public static int IndexOfAnyExceptWhiteSpace => 0;
                }
            }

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
            CodeFixTestRunner.StrictWarnings with { SuppressedDiagnosticIds = ["CS0436"] });
    }
}
