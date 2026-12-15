using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class AsyncLambdaAtSyncOverloadAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_AsyncLambdaPassedToTaskDelegateWithAsyncSibling()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncLambdaAtSyncOverloadAnalyzer>("""
            using System;
            using System.Threading.Tasks;
            class C
            {
                void Run(Func<Task> action) { }
                Task RunAsync(Func<Task> action) { return action(); }
                async Task M()
                {
                    await Task.Delay(1);
                    {|E128369:Run(async () => { await Task.Delay(1); })|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_AsyncLambdaPassedToActionWithAsyncSibling()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncLambdaAtSyncOverloadAnalyzer>("""
            using System;
            using System.Threading.Tasks;
            class C
            {
                void Run(Action action) { }
                Task RunAsync(Func<Task> action) { return action(); }
                void M()
                {
                    {|E128369:Run(async () => { await Task.Delay(1); })|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheAsyncSiblingTakesDifferentDelegateParameterTypes()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncLambdaAtSyncOverloadAnalyzer>("""
            using System;
            using System.Threading.Tasks;
            class C
            {
                void Run(Action<int> action) { }
                Task RunAsync(Func<string, Task> action) { return action("value"); }
                void M()
                {
                    Run(async value => { await Task.Delay(value); });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_AsyncAnonymousMethodThroughReceiver()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncLambdaAtSyncOverloadAnalyzer>("""
            using System;
            using System.Threading.Tasks;
            class Runner
            {
                public void Run(Func<Task> action) { }
                public Task RunAsync(Func<Task> action) { return action(); }
            }
            class C
            {
                void M(Runner runner)
                {
                    {|E128369:runner.Run(async delegate { await Task.Delay(1); })|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenTheAsyncOverloadIsCalled()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncLambdaAtSyncOverloadAnalyzer>("""
            using System;
            using System.Threading.Tasks;
            class C
            {
                void Run(Func<Task> action) { }
                Task RunAsync(Func<Task> action) { return action(); }
                async Task M()
                {
                    await RunAsync(async () => { await Task.Delay(1); });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_ForSynchronousLambda()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncLambdaAtSyncOverloadAnalyzer>("""
            using System;
            using System.Threading.Tasks;
            class C
            {
                void Run(Action action) { }
                Task RunAsync(Func<Task> action) { return action(); }
                void M()
                {
                    Run(() => { });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WithoutAsyncSibling()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncLambdaAtSyncOverloadAnalyzer>("""
            using System;
            using System.Threading.Tasks;
            class C
            {
                void Run(Func<Task> action) { }
                void M()
                {
                    Run(async () => { await Task.Delay(1); });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenAsyncSiblingTakesNoTaskDelegate()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncLambdaAtSyncOverloadAnalyzer>("""
            using System;
            using System.Threading.Tasks;
            class C
            {
                void Run(Func<Task> action) { }
                Task RunAsync(Action action) { return Task.CompletedTask; }
                void M()
                {
                    Run(async () => { await Task.Delay(1); });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_ForNonDelegateParameter()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncLambdaAtSyncOverloadAnalyzer>("""
            using System;
            using System.Threading.Tasks;
            class C
            {
                void Run(Delegate action) { }
                Task RunAsync(Func<Task> action) { return action(); }
                void M()
                {
                    Run(async () => { await Task.Delay(1); });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenDelegateReturnsValue()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncLambdaAtSyncOverloadAnalyzer>("""
            using System;
            using System.Threading.Tasks;
            class C
            {
                int Run(Func<Task<int>> action) { return 0; }
                Task<int> RunAsync(Func<Task<int>> action) { return action(); }
                void M()
                {
                    Run(async () => { await Task.Delay(1); return 1; });
                }
            }
            """);
    }
}
