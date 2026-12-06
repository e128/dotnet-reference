using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class CreatedDisposableNotDisposedAnalyzerTests
{
    private const string Stubs = """
                                 public sealed class Resource : System.IDisposable, System.IAsyncDisposable
                                 {
                                     public void Dispose() { }
                                     public System.Threading.Tasks.ValueTask DisposeAsync() => default;
                                     public void Use() { }
                                 }

                                 public sealed class NotDisposable
                                 {
                                 }

                                 public static class Factory
                                 {
                                     public static Resource Create() => new Resource();
                                 }

                                 public static class ServiceProviderExtensions
                                 {
                                     public static T GetRequiredService<T>(this System.IServiceProvider provider) =>
                                         throw new System.NotImplementedException();
                                 }
                                 """;

    private static readonly AnalyzerTestOptions Options = new() { Sources = [Stubs] };

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<CreatedDisposableNotDisposedAnalyzer>(code, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheCreatedLocalIsNeverDisposed()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M()
                               {
                                   var resource = {|E128286:new Resource()|};
                                   _ = resource;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAFactoryResultIsNeverDisposed()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M()
                               {
                                   var resource = {|E128286:Factory.Create()|};
                                   _ = resource;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalIsDisposed()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M()
                               {
                                   var resource = new Resource();
                                   resource.Dispose();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalIsDisposedInAFinally()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M()
                               {
                                   var resource = new Resource();
                                   try
                                   {
                                       resource.Use();
                                   }
                                   finally
                                   {
                                       resource.Dispose();
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalIsUsedInAUsingStatement()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M()
                               {
                                   var resource = new Resource();
                                   using (resource)
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalIsReturned()
    {
        return VerifyAsync("""
                           class C
                           {
                               Resource M()
                               {
                                   var resource = new Resource();
                                   return resource;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalIsPassedAsAnArgument()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M()
                               {
                                   var resource = new Resource();
                                   Use(resource);
                               }

                               static void Use(Resource resource) { }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalIsAssignedToAField()
    {
        return VerifyAsync("""
                           class C
                           {
                               private Resource field = new Resource();

                               void M()
                               {
                                   var resource = new Resource();
                                   field = resource;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalIsCaptured()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M()
                               {
                                   var resource = new Resource();
                                   System.Action action = () => resource.Use();
                                   action();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheInitializerIsNotACreation()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(Resource existing)
                               {
                                   var resource = existing;
                                   _ = resource;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalIsDisposedThroughConfigureAwait()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M()
                               {
                                   var resource = new Resource();
                                   await using (resource.ConfigureAwait(false))
                                   {
                                       _ = resource;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalComesFromTheServiceProvider()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(System.IServiceProvider provider)
                               {
                                   var resource = provider.GetRequiredService<Resource>();
                                   _ = resource;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForATaskLocal()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class C
                           {
                               void M()
                               {
                                   var task = GetAsync();
                                   _ = task;
                               }

                               static Task GetAsync() => Task.CompletedTask;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCompilationIsATestProject()
    {
        return AnalyzerTestRunner.VerifyAsync<CreatedDisposableNotDisposedAnalyzer>(
            """
            class C
            {
                [Xunit.Fact]
                void T()
                {
                    var resource = new Resource();
                    _ = resource;
                }
            }
            """,
            options: new AnalyzerTestOptions
            {
                Sources = [Stubs],
                AdditionalReferences = [MetadataReference.CreateFromFile(typeof(FactAttribute).Assembly.Location)]
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheTypeIsNotDisposable()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M()
                               {
                                   var value = new NotDisposable();
                                   _ = value;
                               }
                           }
                           """);
    }
}
