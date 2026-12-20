using System;
using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DisposeResourceAsynchronouslyBranchCoverageTests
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

    private const string AsyncLocalFunctionSource = """
                                                    using System.Threading.Tasks;

                                                    sealed class C
                                                    {
                                                        void M()
                                                        {
                                                            async Task Local()
                                                            {
                                                                {|E128356:using|} var resource = new Resource();
                                                                await Task.CompletedTask;
                                                            }

                                                            _ = Local();
                                                        }
                                                    }
                                                    """;

    private const string TaskLocalFunctionSource = """
                                                   using System.Threading.Tasks;

                                                   sealed class C
                                                   {
                                                       void M()
                                                       {
                                                           Task Local()
                                                           {
                                                               {|E128356:using|} (var resource = new Resource())
                                                               {
                                                               }

                                                               return Task.CompletedTask;
                                                           }

                                                           _ = Local();
                                                       }
                                                   }
                                                   """;

    private const string SyncScopesSource = """
                                            using System;

                                            sealed class C
                                            {
                                                C()
                                                {
                                                    using var resource = new Resource();
                                                }

                                                int Property
                                                {
                                                    get
                                                    {
                                                        using var resource = new Resource();
                                                        return 0;
                                                    }
                                                }

                                                void M()
                                                {
                                                    void Local()
                                                    {
                                                        using var resource = new Resource();
                                                    }

                                                    Action callback = () =>
                                                    {
                                                        using var resource = new Resource();
                                                    };

                                                    Local();
                                                    callback();
                                                }
                                            }
                                            """;

    private const string UnsupportedUsingSource = """
                                                  using System.Threading.Tasks;

                                                  sealed class C
                                                  {
                                                      async Task M()
                                                      {
                                                          using (new Resource())
                                                          {
                                                          }

                                                          using (Resource first = new(), second = new())
                                                          {
                                                          }

                                                          using Resource third = new(), fourth = new();
                                                          await using (var fifth = new Resource())
                                                          {
                                                          }

                                                          await Task.CompletedTask;
                                                      }
                                                  }
                                                  """;

    private static readonly AnalyzerTestOptions Options = new() { Sources = [ResourceStub] };

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<DisposeResourceAsynchronouslyAnalyzer>(code, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAsyncLocalFunctionUsesUsingDeclaration()
    {
        return VerifyAsync(AsyncLocalFunctionSource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTaskReturningLocalFunctionUsesUsingStatement()
    {
        return VerifyAsync(TaskLocalFunctionSource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenScopeIsConstructorAccessorOrSynchronousFunction()
    {
        return VerifyAsync(SyncScopesSource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenUsingHasNoSingleDeclaredResource()
    {
        return VerifyAsync(UnsupportedUsingSource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAsyncLambdaUsesUsingDeclaration()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           sealed class C
                           {
                               void M()
                               {
                                   Func<Task> callback = async () =>
                                   {
                                       {|E128356:using|} var resource = new Resource();
                                       await Task.CompletedTask;
                                   };
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenUsingSitsInsideNestedBlockOfAsyncMethod()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           sealed class C
                           {
                               async Task M(bool flag)
                               {
                                   if (flag)
                                   {
                                       {|E128356:using|} var resource = new Resource();
                                   }

                                   await Task.CompletedTask;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTypeParameterOnlyConstrainedToDisposable()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           sealed class C
                           {
                               async Task M<T>(T resource) where T : System.IDisposable
                               {
                                   using var scope = resource;
                                   await Task.CompletedTask;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_RejectsNullContext()
    {
        _ = Assert.Throws<ArgumentNullException>(static () => new DisposeResourceAsynchronouslyAnalyzer().Initialize(null!));
    }
}
