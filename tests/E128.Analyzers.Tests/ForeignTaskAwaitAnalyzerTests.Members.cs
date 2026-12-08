using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed partial class ForeignTaskAwaitAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenOuterTaskIsInitializedInsideTheDelegateBeforeTheAwait()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Tests
            {
                JoinableTaskFactory jtf;

                public void Test()
                {
                    System.Threading.Tasks.Task task;
                    jtf.Run(async delegate
                    {
                        task = SomeOperationAsync();
                        await task;
                    });
                }

                public Task SomeOperationAsync() => Task.CompletedTask;
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTaskIsInitializedBothOutsideAndInsideTheDelegate()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Tests
            {
                JoinableTaskFactory jtf;

                public void Test()
                {
                    System.Threading.Tasks.Task task = SomeOperationAsync();
                    jtf.Run(async delegate
                    {
                        task = SomeOperationAsync();
                        await task;
                    });
                }

                public Task SomeOperationAsync() => Task.CompletedTask;
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTaskIsInitializedInsideAConditionalStatement()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Tests
            {
                JoinableTaskFactory jtf;

                public void Test(bool condition)
                {
                    System.Threading.Tasks.Task task = null;
                    jtf.Run(async delegate
                    {
                        if (condition)
                        {
                            task = SomeOperationAsync();
                        }

                        await task;
                    });
                }

                public Task SomeOperationAsync() => Task.CompletedTask;
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenFieldIsAssignedInsideTheDelegateBeforeTheAwait()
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
                        task = SomeOperationAsync();
                        await task;
                    });
                }

                Task SomeOperationAsync() => Task.CompletedTask;
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenPropertyIsAssignedInsideTheMethodBeforeTheAwait()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;

            class Tests
            {
                private Task MyTaskProperty { get; set; }

                async Task GetTask()
                {
                    this.MyTaskProperty = Task.Run(() => { });
                    await this.MyTaskProperty;
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAwaitingAnAsyncMethodCall()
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
                        await SomeOperationAsync();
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
    public Task Silent_WhenAwaitingJoinableTasks()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Tests
            {
                JoinableTaskFactory jtf;

                public void Test()
                {
                    JoinableTask task = jtf.RunAsync(async delegate { await Task.Delay(1000); });
                    jtf.Run(async delegate
                    {
                        await task;
                    });
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenReturnedTaskComesFromAnInvocation()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;

            class Tests
            {
                public Task Test()
                {
                    return SomeOperationAsync();
                }

                public async Task<int> Test2()
                {
                    return await SomeOperationAsync2();
                }

                public Task SomeOperationAsync() => Task.CompletedTask;

                public Task<int> SomeOperationAsync2() => Task.FromResult(3);
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTaskIsPassedAsArgumentAndNoTaskIsReturned()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;

            class Tests
            {
                public static int WaitAndGetResult(Task task)
                {
                    return DoSomethingWith(task);
                }

                private static int DoSomethingWith(Task t) => 3;
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCompletedTasksAreReturned()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System;
            using System.Threading;
            using System.Threading.Tasks;

            class Tests
            {
                static readonly Task MyCompletedTask = Task.CompletedTask;
                static readonly Task MyCompletedTask5 = Task.FromCanceled(new CancellationToken(true));
                static readonly Task MyCompletedTask6 = Task.FromException(new Exception());
                static readonly Task<bool> MyCompletedTask7 = Task.FromResult(true);
                static Task<bool> MyCompletedProperty { get; } = Task.FromResult(true);

                public Task GetTask(int i)
                {
                    switch (i)
                    {
                        case 1: return Task.CompletedTask;
                        case 2: return MyCompletedTask;
                        case 3: return MyCompletedTask5;
                        case 4: return MyCompletedTask6;
                        case 5: return MyCompletedTask7;
                        case 6: return MyCompletedProperty;
                        default: return null;
                    }
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMembersAreMarkedAsCompletedTasks()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System;
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            namespace Microsoft.VisualStudio.Threading
            {
                [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Method)]
                internal sealed class CompletedTaskAttribute : Attribute
                {
                }
            }

            class Tests
            {
                private static Task task = Task.WhenAll(Task.CompletedTask);

                [CompletedTask]
                private static readonly Task CompletedField = Task.WhenAll(Task.CompletedTask);

                [CompletedTask]
                private static Task CompletedProperty { get; } = Task.WhenAll(Task.CompletedTask);

                public Task GetField() => CompletedField;

                public Task GetProperty() => CompletedProperty;
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTaskPropertyBelongsToAnObjectCreatedInTheMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;

            class Tests
            {
                private Task MyTaskProperty { get; set; }

                static async Task GetTask()
                {
                    var obj = new Tests();
                    await obj.MyTaskProperty;

                    var tcs = new TaskCompletionSource<int>();
                    await tcs.Task;

                    TaskCompletionSource<int> tcs2;
                    tcs2 = new TaskCompletionSource<int>();
                    await tcs2.Task;
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLambdaArgumentReturnsATaskMember()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Linq;
            using System.Threading.Tasks;

            class JsonRpc
            {
                internal static JsonRpc Attach() => throw new System.NotImplementedException();
                internal Task Completion { get; }
            }

            class Tests
            {
                static async Task ListenAndWait()
                {
                    JsonRpc[] rpcs = new[] { JsonRpc.Attach(), JsonRpc.Attach() };
                    await Task.WhenAll(rpcs.Select(r => r.Completion));
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLocalTaskIsAwaitedOutsideAnyJoinableTaskDelegate()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;

            class Tests
            {
                async Task<int> RunAsync()
                {
                    var task = Task.Run(() => 1);
                    await Task.Yield();
                    return await task;
                }

                Task Pass()
                {
                    var task = Task.Run(() => 1);
                    return task;
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenParenthesizedAwaitOperandsAreInvocations()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                async Task FooAsync()
                {
                    await (Task.Delay(1));
                    await ((Task.Delay(1)));
                    await (Task.Delay(1).ConfigureAwait(false));
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAsyncVoidMethodAwaitsAField()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;

            class Tests
            {
                private Task task;

                async void Handler()
                {
                    await task;
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTaskParameterIsAwaitedInPlainAsyncMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;

            class Tests
            {
                async Task RunAsync(Task task)
                {
                    await task;
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenDelegateIsNotAnArgumentOfRun()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            class Tests
            {
                void Test()
                {
                    Task task = Task.Run(() => { });
                    Func<Task> work = async () => await task;
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnotherTypeNamedJoinableTaskFactoryRuns()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Contoso
            {
                class JoinableTaskFactory
                {
                    public void Run(Func<Task> work) { }
                }

                class Tests
                {
                    void Test(JoinableTaskFactory jtf)
                    {
                        Task task = Task.Run(() => { });
                        jtf.Run(async delegate { await task; });
                    }
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenConversionOperatorReturnsAValue()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            readonly struct Wrapper
            {
                private readonly byte value;

                public static implicit operator byte(Wrapper value)
                {
                    return value.value;
                }
            }
            """ + Stubs);
    }
}
