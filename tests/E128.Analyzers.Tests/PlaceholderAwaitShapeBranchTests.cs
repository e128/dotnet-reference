using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class PlaceholderAwaitShapeBranchTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheSoleAwaitIsNotAPassThrough()
    {
        return AnalyzerTestRunner.VerifyAsync<PlaceholderAwaitAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            class C
            {
                async Task Mismatch()
                {
                    {|E128385:await Task.FromResult(1)|};
                }

                async Task<long> Widened()
                {
                    return {|E128385:await Task.FromResult(1)|};
                }

                async Task<int> Identity()
                {
                    return (int)await Task.FromResult(1);
                }

                async Task Outer()
                {
                    Func<Task> lambda = async () => { {|E128385:await Task.CompletedTask|}; };
                    await lambda();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_InALocalAsyncIterator()
    {
        return AnalyzerTestRunner.VerifyAsync<PlaceholderAwaitAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;

            class C
            {
                void M()
                {
                    _ = Local();

                    async IAsyncEnumerable<int> Local()
                    {
                        await Task.CompletedTask;
                        yield return 1;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForCustomConfigureAwaitShapes()
    {
        return AnalyzerTestRunner.VerifyAsync<PlaceholderAwaitAnalyzer>("""
            using System.Threading.Tasks;

            namespace Lookalike
            {
                enum ConfigureAwaitOptions { None = 0 }

                sealed class Wrapper
                {
                    public Task ConfigureAwait() => Task.CompletedTask;
                    public Task ConfigureAwait(bool first, bool second) => Task.CompletedTask;
                    public Task ConfigureAwait(int value) => Task.CompletedTask;
                    public Task ConfigureAwait(ConfigureAwaitOptions options) => Task.CompletedTask;
                }

                class C
                {
                    async Task M(Wrapper wrapper)
                    {
                        await wrapper.ConfigureAwait();
                        await wrapper.ConfigureAwait(true, false);
                        await wrapper.ConfigureAwait(5);
                        await wrapper.ConfigureAwait(ConfigureAwaitOptions.None);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForZeroDelayConstantsOfWiderTypes()
    {
        return AnalyzerTestRunner.VerifyAsync<PlaceholderAwaitAnalyzer>("""
            using System.Threading.Tasks;

            class C
            {
                void Work() { }

                async Task Long()
                {
                    Work();
                    {|E128385:await Task.Delay((int)0L)|};
                }

                async Task Unsigned()
                {
                    Work();
                    {|E128385:await Task.Delay((int)0u)|};
                }

                async Task Fractional()
                {
                    Work();
                    {|E128385:await Task.Delay((int)0.0)|};
                }

                async Task Single()
                {
                    Work();
                    {|E128385:await Task.Delay((int)0.0f)|};
                }

                async Task Decimal()
                {
                    Work();
                    {|E128385:await Task.Delay((int)0.0m)|};
                }
            }
            """);
    }
}
