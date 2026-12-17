using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DecimalGetBitsAllocationAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAllocatingOverloadIsCalled()
    {
        return AnalyzerTestRunner.VerifyAsync<DecimalGetBitsAllocationAnalyzer>("""
            class C
            {
                int M(decimal value)
                {
                    var bits = {|E128403:decimal.GetBits(value)|};
                    return bits[0];
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenSpanOverloadIsCalled()
    {
        return AnalyzerTestRunner.VerifyAsync<DecimalGetBitsAllocationAnalyzer>("""
            using System;

            class C
            {
                int M(decimal value)
                {
                    Span<int> bits = stackalloc int[4];
                    decimal.GetBits(value, bits);
                    return bits[0];
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLocalGetBitsSharesTheName()
    {
        return AnalyzerTestRunner.VerifyAsync<DecimalGetBitsAllocationAnalyzer>("""
            class C
            {
                static int[] GetBits(decimal value) => new int[4];

                int M(decimal value)
                {
                    var bits = GetBits(value);
                    return bits[0];
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTargetFrameworkLacksSpanOverload()
    {
        return AnalyzerTestRunner.VerifyAsync<DecimalGetBitsAllocationAnalyzer>(
            """
            class C
            {
                int M(decimal value)
                {
                    var bits = decimal.GetBits(value);
                    return bits[0];
                }
            }
            """,
            options: new AnalyzerTestOptions { References = ReferenceAssemblies.NetStandard.NetStandard20 });
    }
}
