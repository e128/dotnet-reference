using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

/// <summary>
///     E128303 parity fixtures. Each case mirrors a public VSTHRD003 case, with the documented
///     narrowing: the rule reports only a field, a property, a parameter, or a captured local
///     that never receives a task inside the awaiting function.
/// </summary>
public sealed partial class ForeignTaskAwaitAnalyzerTests
{
    private const string Stubs = UnawaitedSwitchToMainThreadAnalyzerTests.Stubs;

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheThreadingLibraryIsAbsent()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;

            class Tests
            {
                Task _field;

                public Task Property { get; set; }

                public async Task TestAsync()
                {
                    await _field;
                    await Property;
                }

                public Task Forward(Task task) => task;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLocalTasksAreDefinedOutsideRunDelegate()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Tests
            {
                JoinableTaskFactory jtf;

                public void Test()
                {
                    System.Threading.Tasks.Task task1 = SomeOperationAsync();
                    System.Threading.Tasks.Task task2 = SomeOperationAsync();
                    jtf.Run(async delegate
                    {
                        await {|E128303:task1|};
                        await ({|E128303:task2|});
                    });
                }

                public async Task<int> SomeOperationAsync()
                {
                    await Task.Delay(1000);
                    return 100;
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenGenericLocalTaskIsDefinedOutsideRunDelegate()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Tests
            {
                JoinableTaskFactory jtf;

                public void Test()
                {
                    Task<int> task = SomeOperationAsync();
                    jtf.Run(async delegate
                    {
                        await {|E128303:task|};
                    });
                }

                public Task<int> SomeOperationAsync() => Task.FromResult(100);
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLocalTaskIsDefinedOutsideRunAsyncDelegate()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Tests
            {
                JoinableTaskFactory jtf;

                public void Test()
                {
                    Task<int> task = SomeOperationAsync();
                    jtf.RunAsync(async delegate
                    {
                        await {|E128303:task|};
                    });
                }

                public Task<int> SomeOperationAsync() => Task.FromResult(100);
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLocalTaskIsDefinedOutsideParenthesizedLambda()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Tests
            {
                JoinableTaskFactory jtf;

                public void Test()
                {
                    Task<int> task = SomeOperationAsync();
                    jtf.Run(async () =>
                    {
                        await {|E128303:task|};
                    });
                }

                public Task<int> SomeOperationAsync() => Task.FromResult(100);
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenParameterTaskIsReturnedDirectlyFromLambda()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Tests
            {
                JoinableTaskFactory jtf;

                public T WaitAndGetResult<T>(Task<T> task)
                {
                    return jtf.Run(() => {|E128303:task|});
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenParameterTaskIsReturnedDirectlyFromBlockDelegate()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Tests
            {
                JoinableTaskFactory jtf;

                public T WaitAndGetResult<T>(Task<T> task)
                {
                    return jtf.Run(() => { return {|E128303:task|}; });
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFieldAssignedOutsideLambdaIsReturnedFromRun()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Tests
            {
                private Task task;
                private JoinableTaskFactory jtf;

                public void Test()
                {
                    this.task = this.jtf.RunAsync(async () => await Task.Yield()).Task;
                    this.jtf.Run(() => {|E128303:this.task|});
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenStaticFieldIsAwaitedInRunDelegate()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Program
            {
                static Task t;
                static JoinableTaskFactory jtf;

                static void Main(string[] args)
                {
                    jtf.Run(async delegate
                    {
                        await {|E128303:t|};
                    });
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFieldIsAwaitedWithThisQualifierInRunDelegate()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Tests
            {
                Task task;
                JoinableTaskFactory jtf;

                public void Test()
                {
                    jtf.Run(async delegate
                    {
                        await {|E128303:this.task|};
                    });
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTaskFromOuterDelegateIsAwaitedInNestedRunAsyncDelegate()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Tests
            {
                JoinableTaskFactory jtf;

                public void Test()
                {
                    jtf.Run(async () =>
                    {
                        Task<int> task = SomeOperationAsync();
                        await jtf.RunAsync(async () =>
                        {
                            await {|E128303:task|};
                            return;
                        });
                    });
                }

                public Task<int> SomeOperationAsync() => Task.FromResult(100);
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenDerivedFactoryRunsTheDelegate()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class MyJoinableTaskFactory : JoinableTaskFactory { }

            class Tests
            {
                public void Test(MyJoinableTaskFactory myjtf)
                {
                    Task<int> task = SomeOperationAsync();
                    myjtf.Run(async () =>
                    {
                        await {|E128303:task|};
                    });
                }

                public Task<int> SomeOperationAsync() => Task.FromResult(100);
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTaskIsAssignedOnlyAfterTheAwait()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Tests
            {
                JoinableTaskFactory jtf;

                public void Test()
                {
                    Task task = null;
                    jtf.Run(async delegate
                    {
                        await {|E128303:task|};
                        task = SomeOperationAsync();
                    });
                }

                public Task SomeOperationAsync() => Task.CompletedTask;
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFieldIsReturnedDirectlyFromTaskReturningMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;

            class Tests
            {
                private Task task;

                public Task GetTask()
                {
                    return {|E128303:task|};
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFieldIsReturnedFromExpressionBodiedMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;

            class Tests
            {
                private Task task;

                public Task GetTask() => {|E128303:task|};
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenParameterIsReturnedFromExpressionBodiedMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;

            class Tests
            {
                public Task GetTask(Task task) => {|E128303:task|};
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFieldIsReturnedAwaitedFromAsyncMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;

            class Tests
            {
                private Task<int> task;

                public async Task<int> AwaitAndGetResult()
                {
                    return await {|E128303:task|};
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenConfiguredFieldIsAwaitedFromAsyncMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;

            class Tests
            {
                private Task task;

                public async Task AwaitAndGetResult()
                {
                    await {|E128303:task|}.ConfigureAwait(false);
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFieldWithThisQualifierIsAwaitedFromAsyncMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;

            class Tests
            {
                private Task task;

                public async Task MyMethodAsync()
                {
                    await {|E128303:this.task|};
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTaskCompletionSourceParameterTaskIsAwaited()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;

            class Tests
            {
                async Task GetTask(TaskCompletionSource<int> tcs)
                {
                    await {|E128303:tcs.Task|};
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTaskCompletionSourceFieldTaskIsAwaited()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;

            class SomeClass
            {
                TaskCompletionSource<bool> tcs = new();

                public async Task MyMethodAsync()
                {
                    await {|E128303:this.tcs.Task|};
                }

                void UnlockProgress()
                {
                    this.tcs.TrySetResult(true);
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTaskPropertyIsAwaited()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;

            class Tests
            {
                private Task MyTaskProperty { get; set; } = Task.Run(() => { });

                async Task GetTask()
                {
                    await {|E128303:this.MyTaskProperty|};
                    await {|E128303:MyTaskProperty|};
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenStaticFieldOfAnotherTypeIsAwaited()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;

            class Consumer
            {
                async Task RunAsync()
                {
                    await {|E128303:State.Task|};
                }
            }

            static class State
            {
                internal static Task Task = System.Threading.Tasks.Task.Delay(1);
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenForeignTasksAreReturnedFromExpressionBodiedMembers()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;

            class Tests
            {
                private static Task task = Task.WhenAll(Task.CompletedTask);
                private static Task ExpressionProperty => {|E128303:task|};
                private static Task ExpressionGetter
                {
                    get => {|E128303:task|};
                }

                private static Task GetTask()
                {
                    Task LocalFunction() => {|E128303:task|};
                    return LocalFunction();
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenMutableFieldHoldsACompletedTask()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;

            class Tests
            {
                private static Task CompletedTask = Task.FromResult(true);

                public Task GetTask()
                {
                    return {|E128303:CompletedTask|};
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenReadOnlyFieldHoldsARunningTask()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;

            class Tests
            {
                private static readonly Task SomeTask = Task.Run(() => true);

                public Task GetTask()
                {
                    return {|E128303:SomeTask|};
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTaskIsDefinedInsideTheDelegate()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Tests
            {
                JoinableTaskFactory jtf;

                public void Test()
                {
                    jtf.Run(async delegate
                    {
                        System.Threading.Tasks.Task task = SomeOperationAsync();
                        await task;
                    });
                }

                public Task SomeOperationAsync() => Task.CompletedTask;
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTaskIsDefinedInsideADelegateSubblock()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Tests
            {
                JoinableTaskFactory jtf;

                public void Test()
                {
                    jtf.Run(async delegate
                    {
                        {
                            System.Threading.Tasks.Task task = SomeOperationAsync();
                            await task;
                        }
                    });
                }

                public Task SomeOperationAsync() => Task.CompletedTask;
            }
            """ + Stubs);
    }
}
