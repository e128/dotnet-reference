using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class SyncCallInAsyncContextCodeFixerGapTests
{
    private static Task VerifyNoFixAsync(string source)
    {
        return CodeFixTestRunner.NoFixAsync<SyncCallInAsyncContextAnalyzer, SyncCallInAsyncContextCodeFixProvider>(
            source,
            new CodeFixTestOptions());
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenCallSitsInsideALocalFunction()
    {
        const string source = """
                              using System.Threading.Tasks;

                              class C
                              {
                                  void Read() { }

                                  Task ReadAsync() { return Task.CompletedTask; }

                                  async Task M()
                                  {
                                      async Task Local()
                                      {
                                          {|E128312:Read()|};
                                          await Task.Yield();
                                      }

                                      await Local();
                                  }
                              }
                              """;

        return VerifyNoFixAsync(source);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenCallIsAConditionalAccess()
    {
        const string source = """
                              using System.Threading.Tasks;

                              class C
                              {
                                  void Read() { }

                                  Task ReadAsync() { return Task.CompletedTask; }

                                  async Task M(C other)
                                  {
                                      other?{|E128312:.Read()|};
                                      await Task.Yield();
                                  }
                              }
                              """;

        return VerifyNoFixAsync(source);
    }
}
