using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DisposeResourceAsynchronouslyAnalyzerTests
{
    private const string ResourceStub = """
                                        sealed class Resource : System.IDisposable, System.IAsyncDisposable
                                        {
                                            public void Dispose()
                                            {
                                            }

                                            public System.Threading.Tasks.ValueTask DisposeAsync() => default;
                                        }
                                        """;

    private static readonly AnalyzerTestOptions Options = new() { Sources = [ResourceStub] };

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<DisposeResourceAsynchronouslyAnalyzer>(code, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTopLevelCodeUsesSynchronousDisposal()
    {
        return AnalyzerTestRunner.VerifyAsync<DisposeResourceAsynchronouslyAnalyzer>(
            """
            using System.Threading.Tasks;

            {|E128356:using|} var resource = new Resource();
            await Task.CompletedTask;
            """,
            options: Options with { OutputKind = OutputKind.ConsoleApplication });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnAsyncMethodUsesAUsingDeclaration()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           sealed class C
                           {
                               async Task M()
                               {
                                   {|E128356:using|} var resource = new Resource();
                                   await Task.CompletedTask;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnAsyncMethodUsesAUsingStatement()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           sealed class C
                           {
                               async Task M()
                               {
                                   {|E128356:using|} (var resource = new Resource())
                                   {
                                   }

                                   await Task.CompletedTask;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheMethodReturnsATask()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           sealed class C
                           {
                               Task M()
                               {
                                   {|E128356:using|} var resource = new Resource();
                                   return Task.CompletedTask;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheScopeIsInATaskReturningLambda()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           sealed class C
                           {
                               void M()
                               {
                                   Func<Task> callback = () =>
                                   {
                                       {|E128356:using|} var resource = new Resource();
                                       return Task.CompletedTask;
                                   };
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheTypeParameterIsConstrainedToAsyncDisposable()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           sealed class C
                           {
                               async Task M<T>(T resource)
                                   where T : System.IDisposable, System.IAsyncDisposable
                               {
                                   {|E128356:using|} var scope = resource;
                                   await Task.CompletedTask;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheDeclarationUsesAwaitUsing()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           sealed class C
                           {
                               async Task M()
                               {
                                   await using var resource = new Resource();
                                   await Task.CompletedTask;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheMethodCannotAwait()
    {
        return VerifyAsync("""
                           sealed class C
                           {
                               void M()
                               {
                                   using var resource = new Resource();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheDeclaredTypeIsDisposableOnly()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           sealed class C
                           {
                               async Task M()
                               {
                                   using System.IDisposable resource = new Resource();
                                   await Task.CompletedTask;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheScopeSitsInALock()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           sealed class C
                           {
                               private readonly object _gate = new();

                               async Task M()
                               {
                                   lock (_gate)
                                   {
                                       using var resource = new Resource();
                                   }

                                   await Task.CompletedTask;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheTypeDoesNotImplementAsyncDisposable()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           sealed class C
                           {
                               async Task M()
                               {
                                   using var resource = new Disposable();
                                   await Task.CompletedTask;
                               }
                           }

                           sealed class Disposable : System.IDisposable
                           {
                               public void Dispose()
                               {
                               }
                           }
                           """);
    }
}
