using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BlockingTaskWaitBranchCoverageTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenGuardChecksAnotherTaskOrLambdaEscapesGuard()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            class C
            {
                void M(Task first, Task second)
                {
                    if (first.IsCompleted)
                    {
                        second.{|E128302:Wait|}();
                        Action later = () => first.{|E128302:Wait|}();
                        _ = later;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAwaitIsInsideAnotherFunction()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class C
            {
                async void M(Task task)
                {
                    async Task Local() => await task;
                    task.{|E128302:Wait|}();
                    await Local();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenWaitAllHasNoTasks()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class C
            {
                Task M()
                {
                    Task.WaitAll();
                    return Task.CompletedTask;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenContinuationWaitsForAnotherTask()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class C
            {
                void M(Task first, Task second)
                {
                    first.ContinueWith(completed => second.{|E128302:Wait|}());
                }
            }
            """);
    }
}
