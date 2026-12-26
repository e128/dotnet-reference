using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class SpanMembershipIndexOfCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<SpanMembershipIndexOfAnalyzer, SpanMembershipIndexOfCodeFixProvider>(
            source,
            fixedCode,
            options: CodeFixTestRunner.StrictWarnings);
    }

    private static Task VerifyNoFixAsync(string source)
    {
        return CodeFixTestRunner.NoFixAsync<SpanMembershipIndexOfAnalyzer, SpanMembershipIndexOfCodeFixProvider>(source);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("span.IndexOf(value) >= 0", "span.Contains(value)")]
    [InlineData("span.IndexOf(value) > -1", "span.Contains(value)")]
    [InlineData("span.IndexOf(value) != -1", "span.Contains(value)")]
    [InlineData("0 <= span.IndexOf(value)", "span.Contains(value)")]
    [InlineData("-1 < span.IndexOf(value)", "span.Contains(value)")]
    [InlineData("-1 != span.IndexOf(value)", "span.Contains(value)")]
    [InlineData("span.IndexOf(value) < 0", "!span.Contains(value)")]
    [InlineData("span.IndexOf(value) == -1", "!span.Contains(value)")]
    [InlineData("span.IndexOf(value) <= -1", "!span.Contains(value)")]
    [InlineData("0 > span.IndexOf(value)", "!span.Contains(value)")]
    [InlineData("-1 == span.IndexOf(value)", "!span.Contains(value)")]
    [InlineData("-1 >= span.IndexOf(value)", "!span.Contains(value)")]
    public Task Fix_ReplacesSpanComparisons(string comparison, string replacement)
    {
        const string prefix = "using System;\nclass C { bool M(ReadOnlySpan<char> span, char value) => ";
        const string suffix = "; }";
        return VerifyFixAsync(
            prefix + "{|E128361:" + comparison + "|}" + suffix,
            prefix + replacement + suffix);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("chars.IndexOf(value) >= 0", "chars.Contains(value)")]
    [InlineData("chars.IndexOf(value) < 0", "!chars.Contains(value)")]
    [InlineData("bytes.IndexOf(b) != -1", "bytes.Contains(b)")]
    [InlineData("0 > data.IndexOf(b)", "!data.Contains(b)")]
    public Task Fix_ReplacesMutableAndByteSpanComparisons(string comparison, string replacement)
    {
        const string prefix = "using System;\nclass C { bool M(Span<char> chars, char value, Span<byte> bytes, ReadOnlySpan<byte> data, byte b) => ";
        const string suffix = "; }";
        return VerifyFixAsync(
            prefix + "{|E128361:" + comparison + "|}" + suffix,
            prefix + replacement + suffix);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_ReplacesNonCharByteSpanComparisons()
    {
        return VerifyFixAsync(
            "using System;\nclass C { bool M(Span<int> ints, Span<short> shorts) => {|E128361:ints.IndexOf(1) >= 0|} && {|E128361:shorts.IndexOf((short)1) < 0|}; }",
            "using System;\nclass C { bool M(Span<int> ints, Span<short> shorts) => ints.Contains(1) && !shorts.Contains((short)1); }");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_KeepsSourceParenthesesAroundANegatedCall()
    {
        return VerifyFixAsync(
            """
            using System;
            class C
            {
                bool M(string s, bool flag) => ({|E128361:s.IndexOf('a') < 0|}) && flag;
            }
            """,
            """
            using System;
            class C
            {
                bool M(string s, bool flag) => (!s.Contains('a')) && flag;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_HandlesANegatedCallInsideAnIsPattern()
    {
        return VerifyFixAsync(
            """
            using System;
            class C
            {
                bool M(string s) => {|E128361:s.IndexOf('a') < 0|} is true;
            }
            """,
            """
            using System;
            class C
            {
                bool M(string s) => !s.Contains('a') is true;
            }
            """);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("text.IndexOf(value) > -1", "text.Contains(value)")]
    [InlineData("text.IndexOf(value) < 0", "!text.Contains(value)")]
    [InlineData("text.IndexOf(value, StringComparison.Ordinal) <= -1", "!text.Contains(value, StringComparison.Ordinal)")]
    [InlineData("0 <= text.IndexOf(value)", "text.Contains(value)")]
    [InlineData("-1 < text.IndexOf(value)", "text.Contains(value)")]
    public Task Fix_ReplacesStringComparisons(string comparison, string replacement)
    {
        const string prefix = "using System;\nclass C { bool M(string text, char value) => ";
        const string suffix = "; }";
        return VerifyFixAsync(
            prefix + "{|E128361:" + comparison + "|}" + suffix,
            prefix + replacement + suffix);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_PreservesReceiverAndArguments()
    {
        return VerifyFixAsync(
            """
            using System;
            class C
            {
                bool M(string s) => {|E128361:(s.Trim()).IndexOf( /* value */ 'a', StringComparison.Ordinal) < 0|};
            }
            """,
            """
            using System;
            class C
            {
                bool M(string s) => !(s.Trim()).Contains( /* value */ 'a', StringComparison.Ordinal);
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_ReplacesAnOrdinalStringSearch()
    {
        return VerifyFixAsync(
            """
            using System;
            class C
            {
                bool M(string text) => {|E128361:text.IndexOf("x", StringComparison.OrdinalIgnoreCase) > -1|};
            }
            """,
            """
            using System;
            class C
            {
                bool M(string text) => text.Contains("x", StringComparison.OrdinalIgnoreCase);
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_ReplacesSpanComparisonOverload()
    {
        return VerifyFixAsync(
            """
            using System;
            class C
            {
                bool M(ReadOnlySpan<char> text, ReadOnlySpan<char> value) =>
                    {|E128361:text.IndexOf(value, StringComparison.Ordinal) <= -1|};
            }
            """,
            """
            using System;
            class C
            {
                bool M(ReadOnlySpan<char> text, ReadOnlySpan<char> value) =>
                    !text.Contains(value, StringComparison.Ordinal);
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_DeclinesWhenContainsBindsToAnotherExtension()
    {
        return VerifyNoFixAsync(
            """
            using System;
            static class Extensions
            {
                public static bool Contains(this ReadOnlySpan<char> span, char c) => false;
            }
            class C
            {
                bool M(ReadOnlySpan<char> text) => {|E128361:text.IndexOf('x') >= 0|};
            }
            """);
    }
}
