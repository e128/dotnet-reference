using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

/// <summary>
///     E128302 parity fixtures. Each case mirrors a public VSTHRD002 case that E128008 does not
///     already own. E128008 owns <c lang="csharp">Task.Result</c> and <c lang="csharp">Task.GetAwaiter()</c>. E128302 owns
///     <c lang="csharp">Task.Wait</c>, <c lang="csharp">Task.WaitAll</c>, <c lang="csharp">Task.WaitAny</c>, and <c lang="csharp">GetResult</c> on a
///     configured awaiter.
/// </summary>
public sealed class BlockingTaskWaitAnalyzerTests
{
    private const string Stubs = UnawaitedSwitchToMainThreadAnalyzerTests.Stubs;

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTaskWaits()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                void F()
                {
                    var task = Task.Run(() => { });
                    task.{|E128302:Wait|}();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenGenericTaskWaitsWithTimeout()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                bool F(Task<int> task)
                {
                    return task.{|E128302:Wait|}(1000);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenWaitUsesConditionalAccess()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                void F(Task task)
                {
                    task?.{|E128302:Wait|}();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenWaitAnyBlocks()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                void F()
                {
                    var task1 = Task.Run(() => { });
                    var task2 = Task.Run(() => { });
                    Task.{|E128302:WaitAny|}(task1, task2);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenWaitAnyResultIsConsumed()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                void F(Task task1, Task task2)
                {
                    int index = Task.{|E128302:WaitAny|}(task1, task2);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenWaitAllBlocks()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                void F()
                {
                    var task1 = Task.Run(() => { });
                    var task2 = Task.Run(() => { });
                    Task.{|E128302:WaitAll|}(task1, task2);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenWaitIsInsideAnAnonymousDelegate()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            class Test
            {
                void F()
                {
                    var task = Task.Run(() => { });
                    Action a = () => task.{|E128302:Wait|}();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenWaitIsInsideActionInTaskReturningMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            class Test
            {
                Task F()
                {
                    Action action = () => Task.Delay(1).{|E128302:Wait|}();
                    return Task.CompletedTask;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenWaitIsInsideActionArgumentInTaskReturningMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System;
            using System.Collections.Generic;
            using System.Threading.Tasks;

            class Test
            {
                Task F()
                {
                    new List<int>().ForEach(i => { Task.Delay(1).{|E128302:Wait|}(); });
                    return Task.CompletedTask;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenWaitIsInsideLocalFunctionInTaskReturningMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                Task F()
                {
                    void Local() => Task.Delay(1).{|E128302:Wait|}();
                    Local();
                    return Task.CompletedTask;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenWaitIsInsideAsyncVoidMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                async void F(Task task)
                {
                    await Task.Yield();
                    task.{|E128302:Wait|}();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenWaitIsInsideAsyncDelegatePassedToJoinableTaskFactoryRun()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                JoinableTaskFactory jtf;

                void F()
                {
                    jtf.Run(async delegate
                    {
                        Task task = Task.Run(() => { });
                        task.{|E128302:Wait|}();
                        await Task.Yield();
                    });
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenConfiguredTaskAwaiterBlocks()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                void F(Task task)
                {
                    task.ConfigureAwait(false).GetAwaiter().{|E128302:GetResult|}();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenConfiguredGenericTaskAwaiterBlocks()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                int F(Task<int> task)
                {
                    return task.ConfigureAwait(false).GetAwaiter().{|E128302:GetResult|}();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenConfiguredValueTaskAwaiterBlocks()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                int F(ValueTask<int> task)
                {
                    return task.ConfigureAwait(false).GetAwaiter().{|E128302:GetResult|}();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTaskIsAwaitedOnlyAfterTheWait()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                async void F()
                {
                    var task = Task.Run(() => { });
                    task.{|E128302:Wait|}();
                    await task;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAwaitedTaskVariableIsReassigned()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                async void F()
                {
                    var task = Task.Run(() => { });
                    await task;
                    task = Task.Run(() => { });
                    task.{|E128302:Wait|}();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenCompletionGuardIsNegatedAndWaitIsInTheGuardedBranch()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                void F(Task task)
                {
                    if (!task.IsCompleted)
                    {
                        task.{|E128302:Wait|}();
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenOnlySomeWaitAllArgumentsWereAwaited()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                async void F(Task first, Task second)
                {
                    await first;
                    Task.{|E128302:WaitAll|}(first, second);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTaskWasAwaitedEarlier()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                async void F()
                {
                    var task = Task.Run(() => { });
                    await task;
                    task.Wait();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTaskWasAwaitedWithConfigureAwait()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                async void F(Task task)
                {
                    await task.ConfigureAwait(false);
                    task.Wait();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTaskWasAwaitedThroughWhenAll()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                async void F(Task first, Task second)
                {
                    await Task.WhenAll(first, second);
                    first.Wait();
                    second.Wait();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenEveryWaitAllArgumentWasAwaitedEarlier()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                async void F(Task first, Task second)
                {
                    await first;
                    await second;
                    Task.WaitAll(first, second);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCompletionPropertyGuardsTheWait()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                void F(Task task)
                {
                    if (task.IsCompleted)
                    {
                        task.Wait();
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenNegatedCompletionGuardSelectsTheElseBranch()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                void F(Task task)
                {
                    if (!task.IsCompletedSuccessfully)
                    {
                        return;
                    }
                    else
                    {
                        task.Wait();
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenWaitIsInTheContinuationOfTheSameTask()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                void F(Task task)
                {
                    task.ContinueWith(t => t.Wait());
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTaskReturningMethodWaits()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                Task F()
                {
                    var task = Task.Run(() => { });
                    task.Wait();
                    return Task.CompletedTask;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAsyncTaskMethodWaits()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                async Task<int> F(Task task)
                {
                    task.Wait();
                    await Task.Yield();
                    return 1;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenSynchronousTaskReturningDelegateWaits()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            class Test
            {
                Task F()
                {
                    Func<Task> action = () =>
                    {
                        Task.Delay(1).Wait();
                        return Task.CompletedTask;
                    };
                    return Task.CompletedTask;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenStaticMainWaits()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class Program
            {
                static void Main()
                {
                    Task.Delay(1).Wait();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenDisposeWaits()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            class Test : IDisposable
            {
                Task pump;

                public void Dispose()
                {
                    pump.Wait();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenJoinableTaskFactoryRunsOrJoins()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                JoinableTaskFactory jtf;

                void F()
                {
                    jtf.Run(async delegate { await Task.Yield(); });
                    var jt = jtf.RunAsync(async delegate { await Task.Yield(); });
                    jt.Join();
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTaskResultIsReadBecauseE128008OwnsIt()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                int F(Task<int> task) => task.Result;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenPlainTaskAwaiterBlocksBecauseE128008OwnsIt()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                int F(Task<int> task) => task.GetAwaiter().GetResult();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnotherTypeDeclaresWait()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class Waiter
            {
                public void Wait() { }
            }

            static class TaskExtensions
            {
                public static void Wait(this Task task, string reason) { }
            }

            class Test
            {
                void F(Waiter waiter, Task task)
                {
                    waiter.Wait();
                    task.Wait("because");
                }
            }
            """);
    }
}
