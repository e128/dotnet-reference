using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class AsyncValueTaskMethodAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task AwaitAfterSynchronousWork_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncValueTaskMethodAnalyzer>("""
            using System.Threading.Tasks;

            class C
            {
                async Task<int> M(ValueTask save)
                {
                    var value = 1;
                    {|E128411:await save|};
                    return value;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ConfigureAwaitAfterSynchronousWork_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncValueTaskMethodAnalyzer>("""
            using System.Threading.Tasks;

            class C
            {
                async Task<int> M(ValueTask save)
                {
                    var value = 1;
                    {|E128411:await save.ConfigureAwait(false)|};
                    return value;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AwaitIsFirstStatement_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncValueTaskMethodAnalyzer>("""
            using System.Threading.Tasks;

            class C
            {
                async Task<int> M(ValueTask save)
                {
                    await save;
                    return 1;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AwaitInsideTry_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncValueTaskMethodAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            class C
            {
                async Task<int> M(ValueTask save)
                {
                    var value = 1;
                    try
                    {
                        await save;
                    }
                    catch (InvalidOperationException)
                    {
                    }

                    return value;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TaskAwaitedAfterSynchronousWork_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncValueTaskMethodAnalyzer>("""
            using System.Threading.Tasks;

            class C
            {
                async Task<int> M(Task save)
                {
                    var value = 1;
                    await save;
                    return value;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task GenericValueTaskAwaited_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncValueTaskMethodAnalyzer>("""
            using System.Threading.Tasks;

            class C
            {
                async Task<int> M(ValueTask<int> save)
                {
                    var value = 1;
                    await save;
                    return value;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task MultipleAwaits_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncValueTaskMethodAnalyzer>("""
            using System.Threading.Tasks;

            class C
            {
                async Task<int> M(ValueTask save, Task other)
                {
                    var value = 1;
                    await save;
                    await other;
                    return value;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NonGenericTaskReturn_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncValueTaskMethodAnalyzer>("""
            using System.Threading.Tasks;

            class C
            {
                async Task M(ValueTask save)
                {
                    var value = 1;
                    await save;
                    _ = value;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AwaitInsideLocalFunction_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncValueTaskMethodAnalyzer>("""
            using System.Threading.Tasks;

            class C
            {
                async Task<int> M(ValueTask save)
                {
                    var value = 1;
                    async Task<int> Local()
                    {
                        await save;
                        return value;
                    }

                    return await Local();
                }
            }
            """);
    }
}
