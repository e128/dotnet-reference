using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class AwaitTaskInUsingExpressionAnalyzerTests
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

                               public Task<Resource> EnterResourceAsync() => Task.FromResult(new Resource());
                           }

                           """;

    private static readonly AnalyzerTestOptions IgnoreCompilerErrors = new() { CompilerDiagnostics = CompilerDiagnostics.None };

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenUsingExpressionIsTaskOfDisposable()
    {
        return AnalyzerTestRunner.VerifyAsync<AwaitTaskInUsingExpressionAnalyzer>("""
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

                           class C
                           {
                               void M(AsyncLock gate)
                               {
                                   using ({|E128299:gate.EnterAsync()|})
                                   {
                                   }
                               }
                           }
                           """, options: IgnoreCompilerErrors);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenUsingDeclarationIsTaskOfDisposable()
    {
        return AnalyzerTestRunner.VerifyAsync<AwaitTaskInUsingExpressionAnalyzer>("""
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

                           class C
                           {
                               void M(AsyncLock gate)
                               {
                                   using var releaser = {|E128299:gate.EnterAsync()|};
                               }
                           }
                           """, options: IgnoreCompilerErrors);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenUsingExpressionAwaitsTheTask()
    {
        return AnalyzerTestRunner.VerifyAsync<AwaitTaskInUsingExpressionAnalyzer>("""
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

                           class C
                           {
                               async Task M(AsyncLock gate)
                               {
                                   using (await gate.EnterAsync())
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTaskResultIsNotDisposable()
    {
        return AnalyzerTestRunner.VerifyAsync<AwaitTaskInUsingExpressionAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               static Task<string> GetAsync() => Task.FromResult(string.Empty);

                               void M()
                               {
                                   using (GetAsync())
                                   {
                                   }
                               }
                           }
                           """, options: IgnoreCompilerErrors);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenUsingExpressionIsTaskOfDisposableInAsyncMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<AwaitTaskInUsingExpressionAnalyzer>(Prelude + """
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
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenUsingExpressionIsTaskLocal()
    {
        return AnalyzerTestRunner.VerifyAsync<AwaitTaskInUsingExpressionAnalyzer>(Prelude + """
                           class C
                           {
                               void M()
                               {
                                   Task<IDisposable> gate = Task.FromResult<IDisposable>(new Resource());
                                   using ({|E128299:gate|})
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenUsingStatementDeclarationInitializerIsTask()
    {
        return AnalyzerTestRunner.VerifyAsync<AwaitTaskInUsingExpressionAnalyzer>(Prelude + """
                           class C
                           {
                               void M(AsyncLock gate)
                               {
                                   using (var releaser = {|E128299:gate.EnterAsync()|})
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenDeclarationNamesTheInterfaceType()
    {
        return AnalyzerTestRunner.VerifyAsync<AwaitTaskInUsingExpressionAnalyzer>(Prelude + """
                           class C
                           {
                               void M(AsyncLock gate)
                               {
                                   using IDisposable releaser = {|E128299:gate.EnterAsync()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenUsingExpressionIsCompound()
    {
        return AnalyzerTestRunner.VerifyAsync<AwaitTaskInUsingExpressionAnalyzer>(Prelude + """
                           class C
                           {
                               void M(Task<IDisposable> first, Task<IDisposable> second)
                               {
                                   using ({|E128299:first ?? second|})
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAwaitedResultIsAnotherTask()
    {
        return AnalyzerTestRunner.VerifyAsync<AwaitTaskInUsingExpressionAnalyzer>(Prelude + """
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
    public Task Reports_WhenResultTypeImplementsDisposable()
    {
        return AnalyzerTestRunner.VerifyAsync<AwaitTaskInUsingExpressionAnalyzer>(Prelude + """
                           class C
                           {
                               void M(AsyncLock gate)
                               {
                                   using ({|E128299:gate.EnterResourceAsync()|})
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenResultIsConstrainedToDisposable()
    {
        return AnalyzerTestRunner.VerifyAsync<AwaitTaskInUsingExpressionAnalyzer>(Prelude + """
                           class C
                           {
                               void M<T>(Task<T> pending) where T : IDisposable
                               {
                                   using ({|E128299:pending|})
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTaskTypeIsDerived()
    {
        return AnalyzerTestRunner.VerifyAsync<AwaitTaskInUsingExpressionAnalyzer>(Prelude + """
                           sealed class ResourceTask : Task<IDisposable>
                           {
                               public ResourceTask() : base(static () => new Resource()) { }
                           }

                           class C
                           {
                               void M()
                               {
                                   using ({|E128299:new ResourceTask()|})
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenUsingDeclarationAwaitsTheTask()
    {
        return AnalyzerTestRunner.VerifyAsync<AwaitTaskInUsingExpressionAnalyzer>(Prelude + """
                           class C
                           {
                               async Task M(AsyncLock gate)
                               {
                                   using var releaser = await gate.EnterAsync();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenUsingStatementDeclarationAwaitsTheTask()
    {
        return AnalyzerTestRunner.VerifyAsync<AwaitTaskInUsingExpressionAnalyzer>(Prelude + """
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
    public Task Silent_WhenUsingExpressionIsNonGenericTask()
    {
        return AnalyzerTestRunner.VerifyAsync<AwaitTaskInUsingExpressionAnalyzer>(Prelude + """
                           class C
                           {
                               void M()
                               {
                                   using (Task.CompletedTask)
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenResultIsNotDisposableInAsyncMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<AwaitTaskInUsingExpressionAnalyzer>(Prelude + """
                           class C
                           {
                               async Task M(Task<int> pending)
                               {
                                   using (pending)
                                   {
                                   }

                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAwaitUsingStatementHasTaskExpression()
    {
        return AnalyzerTestRunner.VerifyAsync<AwaitTaskInUsingExpressionAnalyzer>(Prelude + """
                           class C
                           {
                               async Task M(AsyncLock gate)
                               {
                                   await using (gate.EnterAsync())
                                   {
                                   }
                               }
                           }
                           """, options: IgnoreCompilerErrors);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAwaitUsingDeclarationHasTaskInitializer()
    {
        return AnalyzerTestRunner.VerifyAsync<AwaitTaskInUsingExpressionAnalyzer>(Prelude + """
                           class C
                           {
                               async Task M(AsyncLock gate)
                               {
                                   await using var releaser = gate.EnterAsync();
                               }
                           }
                           """, options: IgnoreCompilerErrors);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenUserTypeNamedTaskIsDisposable()
    {
        return AnalyzerTestRunner.VerifyAsync<AwaitTaskInUsingExpressionAnalyzer>("""
                           using System;

                           sealed class Task<T> : IDisposable
                           {
                               public void Dispose() { }
                           }

                           class C
                           {
                               void M(Task<IDisposable> pending)
                               {
                                   using (pending)
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenUsingExpressionIsDisposable()
    {
        return AnalyzerTestRunner.VerifyAsync<AwaitTaskInUsingExpressionAnalyzer>("""
                           using System;

                           sealed class Resource : IDisposable
                           {
                               public void Dispose() { }
                           }

                           class C
                           {
                               static Resource Get() => new();

                               void M()
                               {
                                   using (Get())
                                   {
                                   }
                               }
                           }
                           """);
    }
}
