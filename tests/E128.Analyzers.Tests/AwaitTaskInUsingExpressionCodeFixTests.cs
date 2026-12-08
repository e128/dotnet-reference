using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class AwaitTaskInUsingExpressionCodeFixTests
{
    private const string Prelude = """
                           using System;
                           using System.Threading.Tasks;

                           sealed class Resource : IDisposable
                           {
                               public void Dispose() { }
                           }

                           sealed class AsyncLock
                           {
                               public Task<IDisposable> EnterAsync() => Task.FromResult<IDisposable>(new Resource());
                           }

                           """;

    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<AwaitTaskInUsingExpressionAnalyzer, AwaitTaskInUsingExpressionCodeFixProvider>(
            Prelude + source,
            Prelude + fixedCode);
    }

    private static Task VerifyNoFixAsync(string source)
    {
        return CodeFixTestRunner.NoFixAsync<AwaitTaskInUsingExpressionAnalyzer, AwaitTaskInUsingExpressionCodeFixProvider>(
            Prelude + source);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AwaitsUsingExpressionInAsyncMethod()
    {
        return VerifyFixAsync(
            """
            class C
            {
                async Task M(AsyncLock gate)
                {
                    using ({|E128299:gate.EnterAsync()|})
                    {
                    }

                    await Task.Yield();
                }
            }
            """,
            """
            class C
            {
                async Task M(AsyncLock gate)
                {
                    using (await gate.EnterAsync())
                    {
                    }

                    await Task.Yield();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AwaitsUsingDeclarationInitializer()
    {
        return VerifyFixAsync(
            """
            class C
            {
                async Task M(AsyncLock gate)
                {
                    using var releaser = {|E128299:gate.EnterAsync()|};
                    await Task.Yield();
                }
            }
            """,
            """
            class C
            {
                async Task M(AsyncLock gate)
                {
                    using var releaser = await gate.EnterAsync();
                    await Task.Yield();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AwaitsUsingStatementDeclarationInitializer()
    {
        return VerifyFixAsync(
            """
            class C
            {
                async Task M(AsyncLock gate)
                {
                    using (var releaser = {|E128299:gate.EnterAsync()|})
                    {
                    }
                }
            }
            """,
            """
            class C
            {
                async Task M(AsyncLock gate)
                {
                    using (var releaser = await gate.EnterAsync())
                    {
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AwaitsInitializerWhenDeclarationNamesTheInterfaceType()
    {
        return VerifyFixAsync(
            """
            class C
            {
                async Task M(AsyncLock gate)
                {
                    using IDisposable releaser = {|E128299:gate.EnterAsync()|};
                    await Task.Yield();
                }
            }
            """,
            """
            class C
            {
                async Task M(AsyncLock gate)
                {
                    using IDisposable releaser = await gate.EnterAsync();
                    await Task.Yield();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_ParenthesizesCompoundExpression()
    {
        return VerifyFixAsync(
            """
            class C
            {
                async Task M(Task<IDisposable> first, Task<IDisposable> second)
                {
                    using ({|E128299:first ?? second|})
                    {
                    }

                    await Task.Yield();
                }
            }
            """,
            """
            class C
            {
                async Task M(Task<IDisposable> first, Task<IDisposable> second)
                {
                    using (await (first ?? second))
                    {
                    }

                    await Task.Yield();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AwaitsInsideAsyncLocalFunction()
    {
        return VerifyFixAsync(
            """
            class C
            {
                void M(AsyncLock gate)
                {
                    async Task Run()
                    {
                        using ({|E128299:gate.EnterAsync()|})
                        {
                        }

                        await Task.Yield();
                    }

                    _ = Run();
                }
            }
            """,
            """
            class C
            {
                void M(AsyncLock gate)
                {
                    async Task Run()
                    {
                        using (await gate.EnterAsync())
                        {
                        }

                        await Task.Yield();
                    }

                    _ = Run();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AwaitsInsideAsyncLambda()
    {
        return VerifyFixAsync(
            """
            class C
            {
                Func<Task> M(AsyncLock gate)
                {
                    return async () =>
                    {
                        using ({|E128299:gate.EnterAsync()|})
                        {
                        }

                        await Task.Yield();
                    };
                }
            }
            """,
            """
            class C
            {
                Func<Task> M(AsyncLock gate)
                {
                    return async () =>
                    {
                        using (await gate.EnterAsync())
                        {
                        }

                        await Task.Yield();
                    };
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenMethodIsNotAsync()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                void M(AsyncLock gate)
                {
                    using ({|E128299:gate.EnterAsync()|})
                    {
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenLambdaIsNotAsync()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                Action M(AsyncLock gate)
                {
                    return () =>
                    {
                        using ({|E128299:gate.EnterAsync()|})
                        {
                        }
                    };
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenExpressionIsAlreadyAwaited()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                async Task M(Task<Task<IDisposable>> nested)
                {
                    using ({|E128299:await nested|})
                    {
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenDeclarationNamesTheTaskType()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                async Task M(AsyncLock gate)
                {
                    using Task<IDisposable> pending = {|E128299:gate.EnterAsync()|};
                    await Task.Yield();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenImplicitlyTypedLocalIsUsedAsTask()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                async Task M(AsyncLock gate)
                {
                    using var pending = {|E128299:gate.EnterAsync()|};
                    await pending;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenUsingSitsInsideLockStatement()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                private readonly object _gate = new();

                async Task M(AsyncLock gate)
                {
                    lock (_gate)
                    {
                        using ({|E128299:gate.EnterAsync()|})
                        {
                        }
                    }

                    await Task.Yield();
                }
            }
            """);
    }
}
