using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class StackAllocSafetyGuardBranchTests
{
    private static Task VerifyGuardAsync(string condition, string allocation)
    {
        return AnalyzerTestRunner.VerifyAsync<StackAllocSafetyAnalyzer>(
            $$"""
            using System;
            class C
            {
                void M(int length, int count, bool flag)
                {
                    if ({{condition}})
                    {
                        Span<byte> buffer = {{allocation}};
                    }
                }
            }
            """);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("length <= 2048 && length <= 1024")]
    [InlineData("length <= 1024 && flag")]
    [InlineData("flag && length <= 1024")]
    [InlineData("length <= 256 || length <= 1024")]
    [InlineData("1024 >= length")]
    [InlineData("1025 > length")]
    [InlineData("length < 1025")]
    [InlineData("length == 1024")]
    [InlineData("1024 == length")]
    public Task Silent_WhenGuardBoundsEveryPath(string condition)
    {
        return VerifyGuardAsync(condition, "stackalloc byte[length]");
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("flag && count > 0")]
    [InlineData("length <= 256 || flag")]
    [InlineData("flag || length <= 256")]
    [InlineData("length <= 256 || length <= 2048")]
    [InlineData("1024 < length")]
    [InlineData("count <= 1024")]
    public Task Reports_WhenGuardDoesNotBoundEveryPath(string condition)
    {
        return VerifyGuardAsync(condition, "{|E128109:stackalloc byte[length]|}");
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("Math.Min(1024, length)", false)]
    [InlineData("Math.Min(length, count)", true)]
    [InlineData("Math.Max(length, 1024)", true)]
    [InlineData("Math.Clamp(length, 0, 1024)", false)]
    [InlineData("Math.Clamp(length, 0, 2048)", true)]
    [InlineData("Math.Clamp(length, 0, count)", true)]
    public Task ChecksInvocationBeforeAcceptingACap(string expression, bool reports)
    {
        var allocation = $"stackalloc byte[{expression}]";
        var markedAllocation = reports ? "{|E128109:" + allocation + "|}" : allocation;
        return AnalyzerTestRunner.VerifyAsync<StackAllocSafetyAnalyzer>(
            $$"""
            using System;
            class C
            {
                void M(int length, int count)
                {
                    Span<byte> buffer = {{markedAllocation}};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnotherTypeDefinesMin()
    {
        return AnalyzerTestRunner.VerifyAsync<StackAllocSafetyAnalyzer>("""
            using System;
            class C
            {
                static int Min(int first, int second) => first;

                void M(int length)
                {
                    Span<byte> buffer = {|E128109:stackalloc byte[Min(length, 1024)]|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ChecksEmptyStructAndIgnoresStaticFields()
    {
        return AnalyzerTestRunner.VerifyAsync<StackAllocSafetyAnalyzer>("""
            using System;
            struct Empty
            {
                public static long Value;
            }
            class C
            {
                void M()
                {
                    Span<Empty> small = stackalloc Empty[1024];
                    Span<Empty> large = {|E128109:stackalloc Empty[1025]|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenStructHasPackedLayout()
    {
        return AnalyzerTestRunner.VerifyAsync<StackAllocSafetyAnalyzer>("""
            using System;
            using System.Runtime.InteropServices;
            [StructLayout(LayoutKind.Sequential, Pack = 1)]
            struct Packed
            {
                public int Value;
            }
            class C
            {
                void M(int length)
                {
                    Span<Packed> constant = {|E128109:stackalloc Packed[1]|};
                    Span<Packed> variable = {|E128109:stackalloc Packed[length]|};
                }
            }
            """);
    }
}
