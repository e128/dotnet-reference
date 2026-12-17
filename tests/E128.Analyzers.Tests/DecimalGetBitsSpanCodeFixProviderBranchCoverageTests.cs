using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DecimalGetBitsSpanCodeFixProviderBranchCoverageTests
{
    private static Task VerifyNoFixAsync(string source)
    {
        return CodeFixTestRunner.NoFixAsync<DecimalGetBitsAllocationAnalyzer, DecimalGetBitsSpanCodeFixProvider>(
            source,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenArgumentIsNamed()
    {
        return VerifyNoFixAsync("""
            class C
            {
                int M(decimal value)
                {
                    var bits = {|E128403:decimal.GetBits(d: value)|};
                    return bits[0];
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenMethodIsAsync()
    {
        return VerifyNoFixAsync("""
            using System.Threading.Tasks;

            class C
            {
                async Task<int> M(decimal value)
                {
                    await Task.Yield();
                    var bits = {|E128403:decimal.GetBits(value)|};
                    return bits[0];
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenMethodIsIterator()
    {
        return VerifyNoFixAsync("""
            using System.Collections.Generic;

            class C
            {
                IEnumerable<int> M(decimal value)
                {
                    var bits = {|E128403:decimal.GetBits(value)|};
                    yield return bits[0];
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenStatementHasTrailingComment()
    {
        return VerifyNoFixAsync("""
            class C
            {
                int M(decimal value)
                {
                    var bits = {|E128403:decimal.GetBits(value)|}; // keep
                    return bits[0];
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenLocalIsCapturedByLambda()
    {
        return VerifyNoFixAsync("""
            using System;

            class C
            {
                int M(decimal value)
                {
                    var bits = {|E128403:decimal.GetBits(value)|};
                    Func<int> read = () => bits[0];
                    return read();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenLocalIsReassigned()
    {
        return VerifyNoFixAsync("""
            class C
            {
                int M(decimal value)
                {
                    var bits = {|E128403:decimal.GetBits(value)|};
                    bits = new int[4];
                    return bits[0];
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenLocalIsReadDirectly()
    {
        return VerifyNoFixAsync("""
            class C
            {
                object M(decimal value)
                {
                    var bits = {|E128403:decimal.GetBits(value)|};
                    return bits;
                }
            }
            """);
    }
}
