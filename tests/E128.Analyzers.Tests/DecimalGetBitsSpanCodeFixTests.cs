using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DecimalGetBitsSpanCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<DecimalGetBitsAllocationAnalyzer, DecimalGetBitsSpanCodeFixProvider>(
            source,
            fixedCode,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_UsesStackallocAndSpanOverload()
    {
        return VerifyFixAsync(
            """
            class C
            {
                int M(decimal value)
                {
                    var bits = {|E128403:decimal.GetBits(value)|};
                    return bits[0];
                }
            }
            """,
            """
            class C
            {
                int M(decimal value)
                {
                    System.Span<int> bits = stackalloc int[4];
                    decimal.GetBits(value, bits);
                    return bits[0];
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_KeepsLengthAndMultipleReads()
    {
        return VerifyFixAsync(
            """
            class C
            {
                int M(decimal value)
                {
                    var bits = {|E128403:decimal.GetBits(value)|};
                    return bits.Length + bits[0] + bits[3];
                }
            }
            """,
            """
            class C
            {
                int M(decimal value)
                {
                    System.Span<int> bits = stackalloc int[4];
                    decimal.GetBits(value, bits);
                    return bits.Length + bits[0] + bits[3];
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenLocalEscapesToMethodCall()
    {
        return CodeFixTestRunner.NoFixAsync<DecimalGetBitsAllocationAnalyzer, DecimalGetBitsSpanCodeFixProvider>("""
            using System;

            class C
            {
                int M(decimal value)
                {
                    var bits = {|E128403:decimal.GetBits(value)|};
                    return Use(bits);
                }

                static int Use(int[] bits) => bits[0];
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenDeclarationSitsInLoop()
    {
        return CodeFixTestRunner.NoFixAsync<DecimalGetBitsAllocationAnalyzer, DecimalGetBitsSpanCodeFixProvider>("""
            class C
            {
                int M(decimal[] values)
                {
                    var sum = 0;
                    foreach (var value in values)
                    {
                        var bits = {|E128403:decimal.GetBits(value)|};
                        sum += bits[0];
                    }

                    return sum;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenDeclarationHasExplicitArrayType()
    {
        return CodeFixTestRunner.NoFixAsync<DecimalGetBitsAllocationAnalyzer, DecimalGetBitsSpanCodeFixProvider>("""
            class C
            {
                int M(decimal value)
                {
                    int[] bits = {|E128403:decimal.GetBits(value)|};
                    return bits[0];
                }
            }
            """);
    }
}
