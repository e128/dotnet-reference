using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class TaskReturnedFromUsingAnalyzerTests
{
    private const string ClientStub = """
                                      namespace N
                                      {
                                          public sealed class Client : System.IDisposable
                                          {
                                              public void Dispose() { }
                                              public System.Threading.Tasks.Task<string> GetAsync() =>
                                                  System.Threading.Tasks.Task.FromResult(string.Empty);
                                              public int Value => 0;
                                          }

                                          public sealed class AsyncClient : System.IAsyncDisposable
                                          {
                                              public System.Threading.Tasks.ValueTask DisposeAsync() => default;
                                              public System.Threading.Tasks.ValueTask<string> GetAsync() => default;
                                          }
                                      }
                                      """;

    private static readonly AnalyzerTestOptions Options = new() { Sources = [ClientStub] };

    private const string Usings = """
                                  using System.Threading.Tasks;
                                  using N;

                                  """;

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<TaskReturnedFromUsingAnalyzer>(
            Usings + code,
            options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAUsingStatementReturnsATask()
    {
        return VerifyAsync("""
                           class C
                           {
                               Task<string> M()
                               {
                                   using (var client = new Client())
                                   {
                                       return {|E128290:client.GetAsync()|};
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAUsingDeclarationReturnsATask()
    {
        return VerifyAsync("""
                           class C
                           {
                               Task<string> M()
                               {
                                   using var client = new Client();
                                   return {|E128290:client.GetAsync()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnAwaitUsingAwaitsTheTask()
    {
        return VerifyAsync("""
                           class C
                           {
                               async ValueTask<string> M()
                               {
                                   await using var client = new AsyncClient();
                                   return await client.GetAsync();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAUsingExpressionReturnsATask()
    {
        return VerifyAsync("""
                           class C
                           {
                               Task<string> M(Client client)
                               {
                                   using (client)
                                   {
                                       return {|E128290:client.GetAsync()|};
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheTaskIsAwaited()
    {
        return VerifyAsync("""
                           class C
                           {
                               async Task<string> M()
                               {
                                   using var client = new Client();
                                   return await client.GetAsync();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheReturnedTaskUsesAnotherReceiver()
    {
        return VerifyAsync("""
                           class C
                           {
                               Task<string> M(Client client)
                               {
                                   using var other = new Client();
                                   return client.GetAsync();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheReturnedValueIsNotATask()
    {
        return VerifyAsync("""
                           class C
                           {
                               int M()
                               {
                                   using var client = new Client();
                                   return client.Value;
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
                               Task<string> M()
                               {
                                   using var client = new Client();
                                   return Local();
                                   Task<string> Local() => client.GetAsync();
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
                               Task<string> M()
                               {
                                   using (var client = new Client())
                                   {
                                       _ = client.Value;
                                   }

                                   return Task.FromResult(string.Empty);
                               }
                           }
                           """);
    }
}
