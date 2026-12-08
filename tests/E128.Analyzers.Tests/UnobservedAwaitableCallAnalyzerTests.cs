using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class UnobservedAwaitableCallAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<UnobservedAwaitableCallAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSyncMethodDropsTask()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class Test
                           {
                               void Foo()
                               {
                                   {|E128318:BarAsync()|};
                               }

                               Task BarAsync() => null;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSyncDelegateInsideAsyncMethodDropsTask()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class Test
                           {
                               async Task Foo()
                               {
                                   await Task.Run(delegate
                                   {
                                       {|E128318:BarAsync()|};
                                   });
                               }

                               Task BarAsync() => null;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSyncLocalFunctionInsideAsyncMethodDropsTask()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class Test
                           {
                               async Task DoOperationAsync()
                               {
                                   DoOperationInner();
                                   void DoOperationInner()
                                   {
                                       {|E128318:HelperAsync()|};
                                   }
                               }

                               void DoOperation()
                               {
                                   {|E128318:HelperAsync()|};
                               }

                               Task HelperAsync() => Task.CompletedTask;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenContinueWithResultIsDropped()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class Test
                           {
                               void Foo()
                               {
                                   {|E128318:BarAsync().ContinueWith(_ => { })|};
                               }

                               Task BarAsync() => null;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenConfiguredAwaitableIsDropped()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class Test
                           {
                               void Foo()
                               {
                                   {|E128318:BarAsync().ConfigureAwait(false)|};
                                   {|E128318:BazAsync().ConfigureAwait(false)|};
                                   {|E128318:QuxAsync().ConfigureAwait(false)|};
                               }

                               Task BarAsync() => Task.CompletedTask;

                               Task<int> BazAsync() => Task.FromResult(0);

                               ValueTask QuxAsync() => default;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenValueTaskIsDropped()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class Test
                           {
                               void Foo()
                               {
                                   {|E128318:BarAsync()|};
                               }

                               ValueTask BarAsync() => default;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenCustomAwaitableIsDropped()
    {
        return VerifyAsync("""
                           using System;
                           using System.Runtime.CompilerServices;

                           class Test
                           {
                               void Foo()
                               {
                                   {|E128318:BarAsync()|};
                               }

                               CustomTask BarAsync() => new CustomTask();
                           }

                           class CustomTask
                           {
                               public CustomAwaitable GetAwaiter() => new CustomAwaitable();
                           }

                           class CustomAwaitable : INotifyCompletion
                           {
                               public bool IsCompleted { get; } = true;

                               public void OnCompleted(Action continuation)
                               {
                               }

                               public void GetResult()
                               {
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenDerivedCustomAwaitableIsDropped()
    {
        return VerifyAsync("""
                           using System.Runtime.CompilerServices;

                           class Test
                           {
                               void Foo()
                               {
                                   {|E128318:BarAsync()|};
                               }

                               DerivedCustomTask BarAsync() => new();
                           }

                           class CustomTask
                           {
                               public TaskAwaiter GetAwaiter() => default;
                           }

                           class DerivedCustomTask : CustomTask
                           {
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenConditionalAccessDropsTask()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class Test
                           {
                               void Foo(Test tester)
                               {
                                   tester?{|E128318:.BarAsync()|};
                               }

                               Task BarAsync() => null;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFinalizerDropsTask()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           public class Test : IAsyncDisposable
                           {
                               ~Test()
                               {
                                   {|E128318:Task.Run(async () => await DisposeAsync().ConfigureAwait(false))|};
                               }

                               public async ValueTask DisposeAsync()
                               {
                                   await Task.Delay(5000);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTaskReturningNonAsyncMethodDropsTask()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class Test
                           {
                               Task Foo()
                               {
                                   {|E128318:BarAsync()|};
                                   return Task.CompletedTask;
                               }

                               Task BarAsync() => Task.CompletedTask;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenResultAssignedToLocalOrField()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class Test
                           {
                               Task t;

                               void Foo()
                               {
                                   Task local = BarAsync();
                                   this.t = BarAsync();
                                   _ = BarAsync();
                               }

                               Task BarAsync() => null;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenResultPassedReturnedOrCoalesced()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class Test
                           {
                               void Foo()
                               {
                                   OtherMethod(BarAsync());
                               }

                               Task Bar()
                               {
                                   return BarAsync();
                               }

                               static Task Shake(Test tree) => tree?.BarAsync() ?? Task.CompletedTask;

                               Task BarAsync() => null;

                               void OtherMethod(Task t) { }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCallSitsInAsyncMethod()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class Test
                           {
                               async Task FooAsync()
                               {
                                   BarAsync();
                                   await Task.Yield();
                               }

                               Task BarAsync() => null;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCallSitsInAsyncLambdaOrAsyncLocalFunction()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           class Test
                           {
                               void Foo()
                               {
                                   Func<Task> lambda = async () =>
                                   {
                                       BarAsync();
                                       await Task.Yield();
                                   };

                                   async Task Local()
                                   {
                                       BarAsync();
                                       await Task.Yield();
                                   }
                               }

                               Task BarAsync() => null;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenReturnTypeLooksAwaitableButIsNot()
    {
        return VerifyAsync("""
                           using System;

                           class Test
                           {
                               void Foo()
                               {
                                   BarAsync();
                               }

                               NotTask BarAsync() => new NotTask();
                           }

                           class NotTask
                           {
                               public NotAwaitable GetAwaiter() => new NotAwaitable();
                           }

                           class NotAwaitable
                           {
                               public bool IsCompleted { get; } = false;

                               public int GetResult() => 0;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCallReturnsVoid()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class Test
                           {
                               void Foo()
                               {
                                   Bar();
                                   Task.Delay(1).Wait();
                               }

                               void Bar() { }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLambdaConvertsToExpressionTree()
    {
        return VerifyAsync("""
                           using System;
                           using System.Linq.Expressions;
                           using System.Threading.Tasks;

                           interface ILogger
                           {
                               Task InfoAsync(string message);
                           }

                           class Mock<T>
                           {
                               public void Verify(Expression<Func<T, Task>> expression, string message) { }
                           }

                           class Test
                           {
                               void TestMethod()
                               {
                                   var mock = new Mock<ILogger>();
                                   mock.Verify(x => x.InfoAsync("test"), "No log should have been written");
                                   Expression<Func<ILogger, Task>> expr = x => x.InfoAsync("test");
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenParenthesizedCallFeedsAwaiter()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           class Class1
                           {
                               public Func<Task<int>> VCLoadMethod;

                               public int? VirtualCurrencyBalances => (VCLoadMethod?.Invoke()).GetAwaiter().GetResult();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCallCannotBind()
    {
        return VerifyAsync("""
                           class Test
                           {
                               void Foo()
                               {
                                   {|CS0103:a|}();
                               }
                           }
                           """);
    }
}
