using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class UnnecessaryAsyncStateMachineAnalyzerTests
{
    private const string TplExtensionsStub = """
        namespace Microsoft.VisualStudio.Threading
        {
            public static class TplExtensions
            {
                public static System.Runtime.CompilerServices.ConfiguredTaskAwaitable ConfigureAwaitRunInline(this System.Threading.Tasks.Task task)
                    => task.ConfigureAwait(false);
            }
        }
        """;

    private static Task VerifyAsync(string code, AnalyzerTestOptions? options = null)
    {
        return AnalyzerTestRunner.VerifyAsync<UnnecessaryAsyncStateMachineAnalyzer>(code, options: options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMethodIsNotAsync()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;

            class C
            {
                Task M() => Task.CompletedTask;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTaskOfTMethodReturnsTheAwaitedTask()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;

            class Test
            {
                Task<string> SomethingElseAsync() => Task.FromResult("result");

                public {|E128325:async|} /* keep this comment */ Task<string> DoSomethingAsync()
                {
                    return await SomethingElseAsync();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTaskMethodEndsWithTheAwait()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;

            class Test
            {
                Task SomethingElseAsync() => Task.CompletedTask;

                {|E128325:async|} Task DoSomethingAsync()
                {
                    await (SomethingElseAsync().ConfigureAwait(false));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenReturnAwaitsAConfiguredTask()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;

            class Test
            {
                Task<int> GetValueAsync() => Task.FromResult(1);

                {|E128325:async|} Task<int> WrapAsync()
                {
                    return await GetValueAsync().ConfigureAwait(true);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenExpressionBodyAwaitsTheTask()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;

            class Test
            {
                Task<int> GetValueAsync() => Task.FromResult(1);

                {|E128325:async|} Task<int> GetValueWrapperAsync() => await GetValueAsync();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAwaitUsesConfigureAwaitRunInline()
    {
        return VerifyAsync(
            """
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                Task SomethingElseAsync() => Task.CompletedTask;

                {|E128325:async|} Task DoSomethingAsync()
                {
                    await (SomethingElseAsync().ConfigureAwaitRunInline());
                }
            }
            """,
            new AnalyzerTestOptions { Sources = [TplExtensionsStub] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenStatementsPrecedeTheTerminalAwait()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;

            class Test
            {
                void Prepare()
                {
                }

                Task SomethingElseAsync() => Task.CompletedTask;

                {|E128325:async|} Task DoSomethingAsync()
                {
                    Prepare();
                    await SomethingElseAsync();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLocalFunctionEndsWithTheAwait()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;

            class Test
            {
                Task<int> GetValueAsync() => Task.FromResult(1);

                Task<int> Run()
                {
                    {|E128325:async|} Task<int> Local() => await GetValueAsync();

                    return Local();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheAwaitedTypeDiffers()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;

            class Test
            {
                Task<string> GetStringAsync() => Task.FromResult("");

                async Task<object> DifferentTaskTypeAsync()
                {
                    return await GetStringAsync();
                }

                async Task NonGenericAwaitsGenericAsync()
                {
                    await GetStringAsync();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheMethodAwaitsMoreThanOnce()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;

            class Test
            {
                async Task MultipleAwaitsAsync()
                {
                    await Task.Yield();
                    await Task.Delay(1);
                }

                async Task<int> TwoReturnAwaitsAsync(bool flag)
                {
                    if (flag)
                    {
                        return await Task.FromResult(1);
                    }

                    return await Task.FromResult(2);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheAwaitIsNotTheLastStatement()
    {
        return VerifyAsync("""
            using System;
            using System.Threading.Tasks;

            class Test
            {
                async Task AwaitIsNotTerminalAsync()
                {
                    await Task.Delay(1);
                    Console.WriteLine();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnEarlierReturnLeavesTheMethod()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;

            class Test
            {
                async Task EarlyReturnAsync(bool flag)
                {
                    if (flag)
                    {
                        return;
                    }

                    await Task.Delay(1);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenATryStatementWrapsTheAwait()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;

            class Test
            {
                async Task AwaitIsInTryAsync()
                {
                    try
                    {
                        await Task.Delay(1);
                    }
                    catch
                    {
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAUsingScopeOwnsAResource()
    {
        return VerifyAsync("""
            using System;
            using System.Threading.Tasks;

            class Test
            {
                async Task UsingDeclarationAsync()
                {
                    using var disposable = new Disposable();
                    await Task.Delay(1);
                }

                async Task UsingStatementAsync()
                {
                    using (new Disposable())
                    {
                        await Task.Delay(1);
                    }
                }

                async Task AwaitUsingAsync()
                {
                    await using (new AsyncDisposable())
                    {
                    }

                    await Task.Delay(1);
                }

                sealed class Disposable : IDisposable
                {
                    public void Dispose()
                    {
                    }
                }

                sealed class AsyncDisposable : IAsyncDisposable
                {
                    public ValueTask DisposeAsync() => default;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnAwaitForeachRuns()
    {
        return VerifyAsync("""
            using System;
            using System.Collections.Generic;
            using System.Threading.Tasks;

            class Test
            {
                async Task AwaitForeachAsync()
                {
                    await foreach (int value in GetValuesAsync())
                    {
                        Console.WriteLine(value);
                    }

                    await Task.Delay(1);
                }

                async IAsyncEnumerable<int> GetValuesAsync()
                {
                    yield break;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheReturnTypeIsNotATask()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;

            class Test
            {
                ValueTask<string> GetValueTaskAsync() => new ValueTask<string>("");

                async ValueTask<string> ValueTaskAsync()
                {
                    return await GetValueTaskAsync();
                }

                async void AsyncVoid()
                {
                    await Task.Delay(1);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenALambdaAwaitsTheTask()
    {
        return VerifyAsync("""
            using System;
            using System.Threading.Tasks;

            class Test
            {
                Func<Task> Create() => async () => await Task.Delay(1);
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheMethodIsNotAsync()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;

            class Test
            {
                Task<int> GetValueAsync() => Task.FromResult(1);

                Task<int> Wrap() => GetValueAsync();
            }
            """);
    }
}
