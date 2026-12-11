using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class InjectedDisposableDisposedAnalyzerTests
{
    private const string ResourceStub = """
                                        public sealed class Resource : System.IDisposable, System.IAsyncDisposable
                                        {
                                            public void Dispose() { }
                                            public System.Threading.Tasks.ValueTask DisposeAsync() => default;
                                        }
                                        """;

    private static readonly AnalyzerTestOptions Options = new() { Sources = [ResourceStub] };

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<InjectedDisposableDisposedAnalyzer>(code, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAParameterIsDisposed()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(Resource resource)
                               {
                                   {|E128288:resource.Dispose()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAParameterIsDisposedAsynchronously()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(Resource resource)
                               {
                                   await {|E128288:resource.DisposeAsync()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAParameterIsUsedInAUsingStatement()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(Resource resource)
                               {
                                   using ({|E128288:resource|})
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAParameterIsUsedInAnAwaitUsingStatement()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(Resource resource)
                               {
                                   await using ({|E128288:resource|})
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAFieldAssignedFromAParameterIsDisposed()
    {
        return VerifyAsync("""
                           class C : System.IDisposable
                           {
                               private readonly Resource resource;

                               public C(Resource resource)
                               {
                                   this.resource = resource;
                               }

                               public void Dispose()
                               {
                                   resource.Dispose();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenALocalAliasIsDisposed()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(Resource resource)
                               {
                                   var local = resource;
                                   local.Dispose();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnOutParameterIsDisposed()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(out Resource resource)
                               {
                                   resource = new Resource();
                                   resource.Dispose();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenARefParameterIsDisposed()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(ref Resource resource)
                               {
                                   resource.Dispose();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAUsingDeclarationAliasesTheParameter()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(Resource resource)
                               {
                                   using var local = resource;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAParameterIsNotDisposable()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(string value)
                               {
                                   _ = value.Trim();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheParameterTypeIsAnInterface()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(System.IDisposable disposable)
                               {
                                   {|E128288:disposable.Dispose()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenADisposedParameterIsACapturedPrimaryConstructorParameter()
    {
        return VerifyAsync("""
                           class C(Resource resource) : System.IDisposable
                           {
                               public void Dispose()
                               {
                                   resource.Dispose();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenACapturedPrimaryConstructorParameterIsDisposedAsynchronously()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class C(Resource resource) : System.IAsyncDisposable
                           {
                               public async ValueTask DisposeAsync()
                               {
                                   await resource.DisposeAsync();
                               }
                           }
                           """);
    }
}
