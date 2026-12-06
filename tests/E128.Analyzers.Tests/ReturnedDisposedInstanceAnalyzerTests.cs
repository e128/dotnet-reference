using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ReturnedDisposedInstanceAnalyzerTests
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
        return AnalyzerTestRunner.VerifyAsync<ReturnedDisposedInstanceAnalyzer>(code, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAUsingStatementReturnsTheLocal()
    {
        return VerifyAsync("""
                           class C
                           {
                               Resource M()
                               {
                                   using (var resource = new Resource())
                                   {
                                       return {|E128289:resource|};
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAUsingDeclarationReturnsTheLocal()
    {
        return VerifyAsync("""
                           class C
                           {
                               Resource M()
                               {
                                   using var resource = new Resource();
                                   return {|E128289:resource|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnExplicitDisposePrecedesTheReturn()
    {
        return VerifyAsync("""
                           class C
                           {
                               Resource M()
                               {
                                   var resource = new Resource();
                                   resource.Dispose();
                                   return {|E128289:resource|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnAwaitUsingDeclarationReturnsTheLocal()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task<Resource> M()
                               {
                                   await using var resource = new Resource();
                                   return {|E128289:resource|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAUsingExpressionReturnsTheParameter()
    {
        return VerifyAsync("""
                           class C
                           {
                               Resource M(Resource resource)
                               {
                                   using (resource)
                                   {
                                       return {|E128289:resource|};
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheReturnCreatesANewValue()
    {
        return VerifyAsync("""
                           class C
                           {
                               Resource M()
                               {
                                   using var resource = new Resource();
                                   return new Resource();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheReturnIsOutsideTheUsingScope()
    {
        return VerifyAsync("""
                           class C
                           {
                               Resource M()
                               {
                                   using (var resource = new Resource())
                                   {
                                       _ = resource;
                                   }

                                   return new Resource();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAFieldIsReturned()
    {
        return VerifyAsync("""
                           class C
                           {
                               private readonly Resource field = new Resource();

                               Resource M()
                               {
                                   using var resource = new Resource();
                                   return field;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheReturnIsInsideANestedFunction()
    {
        return VerifyAsync("""
                           class C
                           {
                               Resource M()
                               {
                                   using var resource = new Resource();
                                   return Local();

                                   Resource Local()
                                   {
                                       return resource;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalIsNotDisposed()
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
    public Task Silent_WhenTheDisposeIsConditional()
    {
        return VerifyAsync("""
                           class C
                           {
                               Resource M(bool flag)
                               {
                                   var resource = new Resource();
                                   if (flag)
                                   {
                                       resource.Dispose();
                                   }

                                   return resource;
                               }
                           }
                           """);
    }
}
