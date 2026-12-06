using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DiscardedDisposableCreationAnalyzerTests
{
    private const string Stubs = """
                                 public sealed class Resource : System.IDisposable
                                 {
                                     public void Dispose() { }
                                 }

                                 public sealed class NotDisposable
                                 {
                                 }

                                 public sealed class Builder
                                 {
                                     public void Add(Resource resource) { }
                                 }

                                 public static class Factory
                                 {
                                     public static Resource Create() => new Resource();
                                     public static int CreateValue() => 0;
                                 }
                                 """;

    private static readonly AnalyzerTestOptions Options = new() { Sources = [Stubs] };

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<DiscardedDisposableCreationAnalyzer>(code, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnObjectCreationIsDiscarded()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M()
                               {
                                   {|E128287:new Resource()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAFactoryResultIsDiscarded()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M()
                               {
                                   {|E128287:Factory.Create()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAStreamFactoryResultIsDiscarded()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M()
                               {
                                   {|E128287:System.IO.File.OpenRead("file.txt")|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCreationIsAnArgument()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(Builder builder)
                               {
                                   builder.Add(new Resource());
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCreationIsAssignedToADiscard()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M()
                               {
                                   _ = new Resource();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCreationIsUsedInAUsingStatement()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M()
                               {
                                   using (new Resource())
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCreationIsStored()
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
    public Task Silent_ForADiscardedTask()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class C
                           {
                               void M()
                               {
                                   GetAsync();
                               }

                               static Task GetAsync() => Task.CompletedTask;
                           }
                           """);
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
                                   new NotDisposable();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheInvocationReturnsANonDisposable()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M()
                               {
                                   Factory.CreateValue();
                               }
                           }
                           """);
    }
}
