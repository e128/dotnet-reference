using System.Threading.Tasks;
using E128.Analyzers.Style;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class AsyncMethodSuffixAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTaskReturningMethodHasNoAsyncSuffix()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               Task {|E128300:Load|}() => Task.CompletedTask;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenValueTaskReturningMethodHasNoAsyncSuffix()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               ValueTask {|E128300:Load|}() => ValueTask.CompletedTask;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenNonAwaitableMethodHasAsyncSuffix()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           class C
                           {
                               bool {|E128300:LoadAsync|}() => true;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTaskReturningMethodHasAsyncSuffix()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               Task LoadAsync() => Task.CompletedTask;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTaskReturningPropertyHasNoAsyncSuffix()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               Task Load => Task.CompletedTask;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenSynchronousMethodHasNoAsyncSuffix()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           class C
                           {
                               void Load() { }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenGenericTaskReturningMethodHasNoAsyncSuffix()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               Task<int> {|E128300:Load|}() => Task.FromResult(1);
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenGenericValueTaskReturningMethodHasNoAsyncSuffix()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               ValueTask<int> {|E128300:Load|}() => new(1);
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAsyncIteratorMethodHasNoAsyncSuffix()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           using System.Collections.Generic;
                           using System.Threading.Tasks;

                           class C
                           {
                               async IAsyncEnumerable<int> {|E128300:Read|}()
                               {
                                   await Task.Yield();
                                   yield return 1;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenMethodReturnsAsyncEnumeratorWithoutAsyncSuffix()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           using System.Collections.Generic;

                           interface IReader
                           {
                               IAsyncEnumerator<int> {|E128300:Open|}();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenReturnTypeImplementsAsyncEnumerable()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           using System.Collections.Generic;
                           using System.Threading;

                           abstract class Feed : IAsyncEnumerable<int>
                           {
                               public abstract IAsyncEnumerator<int> GetAsyncEnumerator(CancellationToken cancellationToken = default);
                           }

                           class C
                           {
                               Feed {|E128300:Open|}() => null!;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenInterfaceMethodHasNoAsyncSuffix()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           using System.Threading.Tasks;

                           interface IService
                           {
                               Task {|E128300:Load|}();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAbstractMethodHasNoAsyncSuffix()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           using System.Threading.Tasks;

                           abstract class C
                           {
                               public abstract Task {|E128300:Load|}();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLocalFunctionHasNoAsyncSuffix()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               void Run()
                               {
                                   Task {|E128300:load|}() => Task.CompletedTask;
                                   _ = load();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenVoidMethodHasAsyncSuffix()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           class C
                           {
                               void {|E128300:LoadAsync|}() { }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLocalFunctionReturnsBoolWithAsyncSuffix()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           class C
                           {
                               void Run()
                               {
                                   bool {|E128300:checkAsync|}() => true;
                                   _ = checkAsync();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenReturnTypeHasNoValidAwaiter()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           class FakeAwaitable
                           {
                               public object GetAwaiter() => new();
                           }

                           class C
                           {
                               FakeAwaitable {|E128300:LoadAsync|}() => new();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenPrivateMethodHasNoAsyncSuffixInGenericType()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           using System.Threading.Tasks;

                           class C<T>
                           {
                               private Task<T> {|E128300:Load|}() => Task.FromResult(default(T)!);
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_OnlyTheBaseDeclaration_WhenMethodOverrides()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           using System.Threading.Tasks;

                           abstract class B
                           {
                               public abstract Task {|E128300:Load|}();
                           }

                           sealed class C : B
                           {
                               public override Task Load() => Task.CompletedTask;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_OnlyTheInterfaceDeclaration_WhenMethodImplementsImplicitly()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           using System.Threading.Tasks;

                           interface IService
                           {
                               Task {|E128300:Load|}();
                           }

                           sealed class C : IService
                           {
                               public Task Load() => Task.CompletedTask;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_OnlyTheInterfaceDeclaration_WhenMethodImplementsExplicitly()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           using System.Threading.Tasks;

                           interface IService
                           {
                               Task {|E128300:Load|}();
                           }

                           sealed class C : IService
                           {
                               Task IService.Load() => Task.CompletedTask;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenOperatorReturnsTask()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           using System.Threading.Tasks;

                           sealed class C
                           {
                               public static Task operator +(C left, C right) => Task.CompletedTask;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMainReturnsTask()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           using System.Threading.Tasks;

                           static class Program
                           {
                               static Task<int> Main() => Task.FromResult(0);
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAsyncIteratorHasAsyncSuffix()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           using System.Collections.Generic;
                           using System.Threading.Tasks;

                           class C
                           {
                               async IAsyncEnumerable<int> ReadAsync()
                               {
                                   await Task.Yield();
                                   yield return 1;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCustomAwaitableHasNoAsyncSuffix()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           using System.Runtime.CompilerServices;

                           sealed class Awaiter : INotifyCompletion
                           {
                               public bool IsCompleted => true;

                               public void GetResult() { }

                               public void OnCompleted(System.Action continuation) { }
                           }

                           sealed class Awaitable
                           {
                               public Awaiter GetAwaiter() => new();
                           }

                           class C
                           {
                               Awaitable Load() => new();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCustomAwaitableHasAsyncSuffix()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           using System.Runtime.CompilerServices;

                           sealed class Awaiter : INotifyCompletion
                           {
                               public bool IsCompleted => true;

                               public void GetResult() { }

                               public void OnCompleted(System.Action continuation) { }
                           }

                           sealed class Awaitable
                           {
                               public Awaiter GetAwaiter() => new();
                           }

                           class C
                           {
                               Awaitable LoadAsync() => new();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenExtensionGetAwaiterMakesTypeAwaitable()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           using System.Runtime.CompilerServices;
                           using System.Threading.Tasks;

                           sealed class Handle
                           {
                           }

                           static class HandleExtensions
                           {
                               public static TaskAwaiter GetAwaiter(this Handle handle) => Task.CompletedTask.GetAwaiter();
                           }

                           class C
                           {
                               Handle LoadAsync() => new();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAsyncVoidMethodHasAsyncSuffix()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               async void RunAsync() => await Task.Yield();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMethodIsNamedAsync()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           class C
                           {
                               void Async() { }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenDisposeAsyncCoreFollowsTheDisposePattern()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           class C : IAsyncDisposable
                           {
                               public async ValueTask DisposeAsync()
                               {
                                   await DisposeAsyncCore();
                                   GC.SuppressFinalize(this);
                               }

                               protected virtual ValueTask DisposeAsyncCore() => ValueTask.CompletedTask;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTypeParameterIsReturnedWithAsyncSuffix()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           class C
                           {
                               T LoadAsync<T>(T value) => value;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCompilationHoldsTestMethods()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           namespace Xunit
                           {
                               [AttributeUsage(AttributeTargets.Method)]
                               public sealed class FactAttribute : Attribute
                               {
                               }
                           }

                           public sealed class SampleTests
                           {
                               [Xunit.Fact]
                               public Task Loads_the_value() => Task.CompletedTask;

                               private Task Load() => Task.CompletedTask;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenPropertyHasAsyncSuffix()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           class C
                           {
                               bool LoadAsync => true;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_OnceForPartialMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncMethodSuffixAnalyzer>("""
                           using System.Threading.Tasks;

                           partial class C
                           {
                               private partial Task {|E128300:Load|}();
                           }

                           partial class C
                           {
                               private partial Task Load() => Task.CompletedTask;
                           }
                           """);
    }
}
