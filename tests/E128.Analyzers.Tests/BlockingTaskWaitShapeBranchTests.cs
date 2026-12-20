using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BlockingTaskWaitShapeBranchTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenWaitAnyRunsInAFieldInitializer()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            sealed class C(Task task)
            {
                private readonly int _index = Task.{|E128302:WaitAny|}(task);

                public int Index => _index;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAFieldTaskOrAnImplicitReceiverWaits()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            class C
            {
                private readonly Task _task = Task.CompletedTask;

                void M()
                {
                    _task.{|E128302:Wait|}();
                }
            }

            sealed class Work : Task
            {
                public Work() : base(static () => { }) { }

                public void Block()
                {
                    {|E128302:Wait|}();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheGuardDoesNotProveCompletionForTheBranch()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            sealed class Gate
            {
                public bool Open;
            }

            class C
            {
                void M(Task task, bool flag, Gate gate)
                {
                    if (task.IsCompleted) { } else { task.{|E128302:Wait|}(); }
                    if (!flag) { } else { task.{|E128302:Wait|}(); }
                    if (gate.Open) { task.{|E128302:Wait|}(); }
                    if (task.Status == TaskStatus.RanToCompletion) { task.{|E128302:Wait|}(); }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenALambdaParameterIsNotATaskContinuation()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            sealed class Box
            {
                public void ContinueWith(Action<Task> action) { }
            }

            class C
            {
                void M(Task first, Box box)
                {
                    Action<Task> stored = completed => completed.{|E128302:Wait|}();
                    stored(first);
                    Run(completed => completed.{|E128302:Wait|}());
                    Pair((state, completed) => completed.{|E128302:Wait|}());
                    box.ContinueWith(completed => completed.{|E128302:Wait|}());
                }

                static void Run(Action<Task> action) { }

                static void Pair(Action<object, Task> action) { }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnotherTypeDeclaresTheBlockingNames()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingTaskWaitAnalyzer>("""
            using System.Threading.Tasks;

            static class Waiter
            {
                public static void WaitAll(params Task[] tasks) { }
            }

            sealed class Batch
            {
                public void WaitAny(Task task) { }
            }

            sealed class Awaiter
            {
                public void GetResult() { }
            }

            class Outer
            {
                public sealed class ConfiguredTaskAwaiter
                {
                    public void GetResult() { }
                }
            }

            class C
            {
                void M(Task task, Batch batch, Awaiter awaiter, Outer.ConfiguredTaskAwaiter nested)
                {
                    Waiter.WaitAll(task);
                    batch.WaitAny(task);
                    awaiter.GetResult();
                    nested.GetResult();
                }
            }
            """);
    }
}
