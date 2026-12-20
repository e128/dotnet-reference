using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class PlaceholderAwaitBranchCoverageTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenRealAwaitBelongsToNestedLambda()
    {
        return AnalyzerTestRunner.VerifyAsync<PlaceholderAwaitAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            class C
            {
                async Task M()
                {
                    Func<Task> other = async () => await Task.Delay(1);
                    {|E128385:await Task.CompletedTask|};
                    _ = other;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAwaitForeachPerformsRealAsyncWork()
    {
        return AnalyzerTestRunner.VerifyAsync<PlaceholderAwaitAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;

            class C
            {
                async Task M(IAsyncEnumerable<int> values)
                {
                    await Task.CompletedTask;
                    await foreach (var value in values)
                    {
                        _ = value;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAwaitUsingPerformsRealAsyncWork()
    {
        return AnalyzerTestRunner.VerifyAsync<PlaceholderAwaitAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            class C
            {
                async Task M(IAsyncDisposable resource)
                {
                    await Task.CompletedTask;
                    await using (resource)
                    {
                    }
                }
            }
            """);
    }
}
