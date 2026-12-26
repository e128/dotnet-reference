using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class SpanMembershipIndexOfAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_EverySpanComparisonForm()
    {
        return AnalyzerTestRunner.VerifyAsync<SpanMembershipIndexOfAnalyzer>("""
            using System;
            class C
            {
                void M(Span<char> chars, ReadOnlySpan<char> text, Span<byte> bytes, Span<short> shorts, Span<int> ints)
                {
                    _ = {|E128361:chars.IndexOf('a') > -1|};
                    _ = {|E128361:chars.IndexOf('a') >= 0|};
                    _ = {|E128361:chars.IndexOf('a') != -1|};
                    _ = {|E128361:chars.IndexOf('a') < 0|};
                    _ = {|E128361:chars.IndexOf('a') == -1|};
                    _ = {|E128361:chars.IndexOf('a') <= -1|};
                    _ = {|E128361:text.IndexOf('a') >= 0|};
                    _ = {|E128361:bytes.IndexOf((byte)1) < 0|};
                    _ = {|E128361:shorts.IndexOf((short)1) >= 0|};
                    _ = {|E128361:ints.IndexOf(1) < 0|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ReversedOperandForms()
    {
        return AnalyzerTestRunner.VerifyAsync<SpanMembershipIndexOfAnalyzer>("""
            using System;
            class C
            {
                void M(Span<char> chars)
                {
                    _ = {|E128361:0 <= chars.IndexOf('a')|};
                    _ = {|E128361:-1 != chars.IndexOf('a')|};
                    _ = {|E128361:-1 < chars.IndexOf('a')|};
                    _ = {|E128361:0 > chars.IndexOf('a')|};
                    _ = {|E128361:-1 == chars.IndexOf('a')|};
                    _ = {|E128361:-1 >= chars.IndexOf('a')|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_StringFormsThatCa2249DoesNotOwn()
    {
        return AnalyzerTestRunner.VerifyAsync<SpanMembershipIndexOfAnalyzer>("""
            using System;
            class C
            {
                void M(string s, char c)
                {
                    _ = {|E128361:s.IndexOf(c) > -1|};
                    _ = {|E128361:s.IndexOf(c) < 0|};
                    _ = {|E128361:s.IndexOf(c) <= -1|};
                    _ = {|E128361:s.IndexOf("x", StringComparison.Ordinal) > -1|};
                    _ = {|E128361:s.IndexOf(c, StringComparison.OrdinalIgnoreCase) < 0|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForStringFormsCa2249Owns()
    {
        return AnalyzerTestRunner.VerifyAsync<SpanMembershipIndexOfAnalyzer>("""
            using System;
            class C
            {
                void M(string s, char c)
                {
                    _ = s.IndexOf(c) >= 0;
                    _ = s.IndexOf(c) == -1;
                    _ = s.IndexOf(c) != -1;
                    _ = -1 == s.IndexOf(c);
                    _ = -1 != s.IndexOf(c);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForCultureSensitiveStringSearch()
    {
        return AnalyzerTestRunner.VerifyAsync<SpanMembershipIndexOfAnalyzer>("""
            using System;
            class C
            {
                void M(string s, char c, StringComparison comparison)
                {
                    _ = s.IndexOf("x") > -1;
                    _ = s.IndexOf("x", StringComparison.CurrentCulture) > -1;
                    _ = s.IndexOf(c, StringComparison.InvariantCulture) < 0;
                    _ = s.IndexOf("x", comparison) > -1;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBoundIsNotALiteral()
    {
        return AnalyzerTestRunner.VerifyAsync<SpanMembershipIndexOfAnalyzer>("""
            using System;
            class C
            {
                const int None = -1;
                bool M(Span<char> chars, int bound)
                {
                    return chars.IndexOf('a') != None || chars.IndexOf('a') >= bound;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheResultIsUsedForMoreThanMembership()
    {
        return AnalyzerTestRunner.VerifyAsync<SpanMembershipIndexOfAnalyzer>("""
            using System;
            class C
            {
                void M(Span<char> chars)
                {
                    var i = chars.IndexOf('a');
                    i = chars.IndexOf('a') + 1;
                    _ = chars.IndexOf('a') > 0;
                    _ = chars.IndexOf('a') is >= 0;
                    Console.WriteLine(chars.IndexOf('a'));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForOtherReceiversAndUserDefinedIndexOf()
    {
        return AnalyzerTestRunner.VerifyAsync<SpanMembershipIndexOfAnalyzer>("""
            using System;
            using System.Collections.Generic;
            class Bag
            {
                public int IndexOf(char value) => -1;
            }
            class C
            {
                bool M(Bag bag, int[] array, List<int> list, char c)
                {
                    return bag.IndexOf(c) >= 0
                        || Array.IndexOf(array, 1) >= 0
                        || list.IndexOf(1) >= 0;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_InsideAnExpressionTree()
    {
        return AnalyzerTestRunner.VerifyAsync<SpanMembershipIndexOfAnalyzer>("""
            using System;
            using System.Linq.Expressions;
            class C
            {
                void M()
                {
                    Expression<Func<string, bool>> tree = x => x.IndexOf('a') > -1;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenNoContainsOverloadExistsOnNetStandard20()
    {
        return AnalyzerTestRunner.VerifyAsync<SpanMembershipIndexOfAnalyzer>("""
            using System;
            class C
            {
                bool M(string s, char c)
                {
                    return s.IndexOf(c) > -1 || s.IndexOf("x", StringComparison.Ordinal) > -1;
                }
            }
            """,
            expected: [],
            options: new AnalyzerTestOptions { References = ReferenceAssemblies.NetStandard.NetStandard20, });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForStartCountAndLookalikeSpanOverloads()
    {
        return AnalyzerTestRunner.VerifyAsync<SpanMembershipIndexOfAnalyzer>("""
            using System;
            namespace My
            {
                public readonly ref struct Span<T>
                {
                    public int IndexOf(T value) => -1;
                    public bool Contains(T value) => false;
                }
            }
            class C
            {
                bool M(string s, char c, My.Span<char> lookalike)
                {
                    return s.IndexOf(c, 1) >= 0
                        || s.IndexOf("x", 1) >= 0
                        || s.IndexOf(c, 1, 1) >= 0
                        || s.IndexOf("x", 1, 1) >= 0
                        || lookalike.IndexOf('a') >= 0;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenComparisonArgumentIsNamedOutOfOrder()
    {
        return AnalyzerTestRunner.VerifyAsync<SpanMembershipIndexOfAnalyzer>("""
            using System;
            class C
            {
                void M(string s)
                {
                    _ = {|E128361:s.IndexOf(comparisonType: StringComparison.Ordinal, value: "x") > -1|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForGeneratedCode()
    {
        return AnalyzerTestRunner.VerifyAsync<SpanMembershipIndexOfAnalyzer>("""
            // <auto-generated/>
            using System;
            class C
            {
                bool M(ReadOnlySpan<char> text) => text.IndexOf('a') >= 0;
            }
            """);
    }
}
