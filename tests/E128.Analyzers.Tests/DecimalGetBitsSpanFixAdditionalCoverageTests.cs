using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DecimalGetBitsSpanFixAdditionalCoverageTests
{
    private static Task VerifyNoFixAsync(string source)
    {
        return CodeFixTestRunner.NoFixAsync<DecimalGetBitsAllocationAnalyzer, DecimalGetBitsSpanCodeFixProvider>(
            source,
            CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenInsideAnAsyncParenthesizedLambda()
    {
        return VerifyNoFixAsync("""
            using System;
            using System.Threading.Tasks;
            class C
            {
                Func<Task<int>> M(decimal value) => async () =>
                {
                    await Task.Yield();
                    var bits = {|E128403:decimal.GetBits(value)|};
                    return bits[0];
                };
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenInsideAnAsyncSimpleLambda()
    {
        return VerifyNoFixAsync("""
            using System;
            using System.Threading.Tasks;
            class C
            {
                Func<decimal, Task<int>> M() => async value =>
                {
                    await Task.Yield();
                    var bits = {|E128403:decimal.GetBits(value)|};
                    return bits[0];
                };
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenInsideAnAsyncAnonymousMethod()
    {
        return VerifyNoFixAsync("""
            using System;
            using System.Threading.Tasks;
            class C
            {
                Func<Task<int>> M(decimal value) => async delegate
                {
                    await Task.Yield();
                    var bits = {|E128403:decimal.GetBits(value)|};
                    return bits[0];
                };
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenInsideAnIteratorLocalFunction()
    {
        return VerifyNoFixAsync("""
            using System.Collections.Generic;
            class C
            {
                IEnumerable<int> M(decimal value)
                {
                    IEnumerable<int> Read()
                    {
                        var bits = {|E128403:decimal.GetBits(value)|};
                        yield return bits[0];
                    }
                    return Read();
                }
            }
            """);
    }
}
