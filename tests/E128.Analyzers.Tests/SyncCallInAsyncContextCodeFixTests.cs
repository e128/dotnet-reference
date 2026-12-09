using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class SyncCallInAsyncContextCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<SyncCallInAsyncContextAnalyzer, SyncCallInAsyncContextCodeFixProvider>(
            source,
            fixedCode,
            options: CodeFixTestRunner.StrictWarnings with { FixAllIterations = 1 });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AwaitsSibling_WhenCallUsesImplicitThis()
    {
        const string source = """
                              using System.Threading.Tasks;

                              class C
                              {
                                  void Read() { }

                                  Task ReadAsync() { return Task.CompletedTask; }

                                  async Task M()
                                  {
                                      {|E128312:Read()|};
                                      await Task.Yield();
                                  }
                              }
                              """;

        const string fixedCode = """
                                 using System.Threading.Tasks;

                                 class C
                                 {
                                     void Read() { }

                                     Task ReadAsync() { return Task.CompletedTask; }

                                     async Task M()
                                     {
                                         await ReadAsync();
                                         await Task.Yield();
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AwaitsSibling_WhenCallHasReceiverAndResult()
    {
        const string source = """
                              using System.Threading.Tasks;

                              class Counter
                              {
                                  public int Count() { return 1; }

                                  public Task<int> CountAsync() { return Task.FromResult(1); }
                              }

                              class C
                              {
                                  async Task M(Counter counter)
                                  {
                                      var n = {|E128312:counter.Count()|};
                                      await Task.Yield();
                                  }
                              }
                              """;

        const string fixedCode = """
                                 using System.Threading.Tasks;

                                 class Counter
                                 {
                                     public int Count() { return 1; }

                                     public Task<int> CountAsync() { return Task.FromResult(1); }
                                 }

                                 class C
                                 {
                                     async Task M(Counter counter)
                                     {
                                         var n = await counter.CountAsync();
                                         await Task.Yield();
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_ParenthesizesAwait_WhenResultFeedsMemberAccess()
    {
        const string source = """
                              using System.Threading.Tasks;

                              class Counter
                              {
                                  public int Count() { return 1; }

                                  public Task<int> CountAsync() { return Task.FromResult(1); }
                              }

                              class C
                              {
                                  async Task M(Counter counter)
                                  {
                                      var text = {|E128312:counter.Count()|}.ToString();
                                      await Task.Yield();
                                  }
                              }
                              """;

        const string fixedCode = """
                                 using System.Threading.Tasks;

                                 class Counter
                                 {
                                     public int Count() { return 1; }

                                     public Task<int> CountAsync() { return Task.FromResult(1); }
                                 }

                                 class C
                                 {
                                     async Task M(Counter counter)
                                     {
                                         var text = (await counter.CountAsync()).ToString();
                                         await Task.Yield();
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AwaitsSibling_WhenFrameworkFileCallRunsInAsyncMethod()
    {
        const string source = """
                              using System.IO;
                              using System.Threading.Tasks;

                              class C
                              {
                                  async Task M(string path)
                                  {
                                      var text = {|E128312:File.ReadAllText(path)|};
                                      await Task.Yield();
                                  }
                              }
                              """;

        const string fixedCode = """
                                 using System.IO;
                                 using System.Threading.Tasks;

                                 class C
                                 {
                                     async Task M(string path)
                                     {
                                         var text = await File.ReadAllTextAsync(path);
                                         await Task.Yield();
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AwaitsAllCalls_WhenFixAllRuns()
    {
        const string source = """
                              using System.Threading.Tasks;

                              class C
                              {
                                  void Read() { }

                                  Task ReadAsync() { return Task.CompletedTask; }

                                  async Task M()
                                  {
                                      {|E128312:Read()|};
                                      {|E128312:Read()|};
                                      await Task.Yield();
                                  }
                              }
                              """;

        const string fixedCode = """
                                 using System.Threading.Tasks;

                                 class C
                                 {
                                     void Read() { }

                                     Task ReadAsync() { return Task.CompletedTask; }

                                     async Task M()
                                     {
                                         await ReadAsync();
                                         await ReadAsync();
                                         await Task.Yield();
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenMethodIsNotAsync()
    {
        const string source = """
                              using System.Threading.Tasks;

                              class C
                              {
                                  void Read() { }

                                  Task ReadAsync() { return Task.CompletedTask; }

                                  Task M()
                                  {
                                      {|E128312:Read()|};
                                      return Task.CompletedTask;
                                  }
                              }
                              """;

        return CodeFixTestRunner.NoFixAsync<SyncCallInAsyncContextAnalyzer, SyncCallInAsyncContextCodeFixProvider>(
            source,
            new CodeFixTestOptions());
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenCallBlocksOnTaskWait()
    {
        const string source = """
                              using System.Threading.Tasks;

                              class C
                              {
                                  async Task M(Task t)
                                  {
                                      {|E128312:t.Wait()|};
                                      await Task.Yield();
                                  }
                              }
                              """;

        return CodeFixTestRunner.NoFixAsync<SyncCallInAsyncContextAnalyzer, SyncCallInAsyncContextCodeFixProvider>(
            source,
            new CodeFixTestOptions());
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenCallSitsInsideLambda()
    {
        const string source = """
                              using System;
                              using System.Threading.Tasks;

                              class C
                              {
                                  void Read() { }

                                  Task ReadAsync() { return Task.CompletedTask; }

                                  void M()
                                  {
                                      Func<Task> work = async () =>
                                      {
                                          {|E128312:Read()|};
                                          await Task.Yield();
                                      };
                                  }
                              }
                              """;

        return CodeFixTestRunner.NoFixAsync<SyncCallInAsyncContextAnalyzer, SyncCallInAsyncContextCodeFixProvider>(
            source,
            new CodeFixTestOptions());
    }


    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_KeepsTypeArguments_WhenSiblingIsGeneric()
    {
        const string source = """
                              using System.Threading.Tasks;

                              class C
                              {
                                  void Load<T>(T value) { }

                                  Task LoadAsync<T>(T value) { return Task.CompletedTask; }

                                  async Task M()
                                  {
                                      {|E128312:Load<int>(1)|};
                                      await Task.Yield();
                                  }
                              }
                              """;

        const string fixedCode = """
                                 using System.Threading.Tasks;

                                 class C
                                 {
                                     void Load<T>(T value) { }

                                     Task LoadAsync<T>(T value) { return Task.CompletedTask; }

                                     async Task M()
                                     {
                                         await LoadAsync<int>(1);
                                         await Task.Yield();
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenCallSitsInsideLockStatement()
    {
        return CodeFixTestRunner.NoFixAsync<SyncCallInAsyncContextAnalyzer, SyncCallInAsyncContextCodeFixProvider>(
            """
            using System.IO;
            using System.Threading.Tasks;

            class C
            {
                private readonly object _gate = new();

                async Task M(string path)
                {
                    lock (_gate)
                    {
                        {|E128312:File.ReadAllText(path)|};
                    }

                    await Task.Yield();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenCallSitsInsideCatchFilter()
    {
        return CodeFixTestRunner.NoFixAsync<SyncCallInAsyncContextAnalyzer, SyncCallInAsyncContextCodeFixProvider>(
            """
            using System;
            using System.IO;
            using System.Threading.Tasks;

            class C
            {
                async Task M(string path)
                {
                    try
                    {
                        await Task.Yield();
                    }
                    catch (Exception) when ({|E128312:File.ReadAllText(path)|}.Length > 0)
                    {
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenCallSitsInsideQueryExpression()
    {
        return CodeFixTestRunner.NoFixAsync<SyncCallInAsyncContextAnalyzer, SyncCallInAsyncContextCodeFixProvider>(
            """
            using System.IO;
            using System.Linq;
            using System.Threading.Tasks;

            class C
            {
                async Task M(string[] paths)
                {
                    var texts = (from p in paths select {|E128312:File.ReadAllText(p)|}).ToList();
                    await Task.Yield();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenCallSitsInsideUnsafeBlock()
    {
        return CodeFixTestRunner.NoFixAsync<SyncCallInAsyncContextAnalyzer, SyncCallInAsyncContextCodeFixProvider>(
            """
            using System.IO;
            using System.Threading.Tasks;

            class C
            {
                async Task M(string path)
                {
                    unsafe
                    {
                        {|E128312:File.ReadAllText(path)|};
                    }

                    await Task.Yield();
                }
            }
            """,
            new CodeFixTestOptions { AllowUnsafe = true });
    }
}
