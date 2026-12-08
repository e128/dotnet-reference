using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class SyncLocalFunctionCallE128CodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<SyncLocalFunctionCallAnalyzer, SyncLocalFunctionCallCodeFixProvider>(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_AddsTaskUsing_WhenFullyQualified()
    {
        const string source = """
                              class C
                              {
                                  void M()
                                  {
                                      async System.Threading.Tasks.Task<string> FetchAsync() =>
                                          await System.Threading.Tasks.Task.FromResult("value");
                                      _ = {|E128096:FetchAsync()|}.Result;
                                  }
                              }
                              """;

        const string fixedCode = """
                                 using System.Threading.Tasks;

                                 class C
                                 {
                                     async Task M()
                                     {
                                         async System.Threading.Tasks.Task<string> FetchAsync() =>
                                             await System.Threading.Tasks.Task.FromResult("value");
                                         _ = await FetchAsync();
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ParenthesizesAwait_WhenResultFeedsMemberAccess()
    {
        const string source = """
                              using System.Threading.Tasks;
                              class C
                              {
                                  void M()
                                  {
                                      async Task<string> NameAsync() => await Task.FromResult("a");
                                      _ = {|E128096:NameAsync()|}.Result.Length;
                                  }
                              }
                              """;

        const string fixedCode = """
                                 using System.Threading.Tasks;
                                 class C
                                 {
                                     async Task M()
                                     {
                                         async Task<string> NameAsync() => await Task.FromResult("a");
                                         _ = (await NameAsync()).Length;
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReplacesWaitWithAwait()
    {
        const string source = """
                              using System.Threading.Tasks;
                              class C
                              {
                                  void M()
                                  {
                                      async Task LoadAsync() { await Task.CompletedTask; }
                                      {|E128096:LoadAsync()|}.Wait();
                                  }
                              }
                              """;

        const string fixedCode = """
                                 using System.Threading.Tasks;
                                 class C
                                 {
                                     async Task M()
                                     {
                                         async Task LoadAsync() { await Task.CompletedTask; }
                                         await LoadAsync();
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    private static Task VerifyNoFixAsync(string source, CodeFixTestOptions? options = null)
    {
        return options is null
            ? CodeFixTestRunner.NoFixAsync<SyncLocalFunctionCallAnalyzer, SyncLocalFunctionCallCodeFixProvider>(source)
            : CodeFixTestRunner.NoFixAsync<SyncLocalFunctionCallAnalyzer, SyncLocalFunctionCallCodeFixProvider>(source, options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenCallSitsInsideLockStatement()
    {
        return VerifyNoFixAsync(
            """
            using System.Threading.Tasks;
            class C
            {
                private readonly object _gate = new();

                void M()
                {
                    async Task<string> NameAsync() => await Task.FromResult("a");
                    lock (_gate)
                    {
                        _ = {|E128096:NameAsync()|}.Result;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenCallSitsInsideQueryExpression()
    {
        return VerifyNoFixAsync(
            """
            using System.Linq;
            using System.Threading.Tasks;
            class C
            {
                void M(int[] items)
                {
                    async Task<string> NameAsync() => await Task.FromResult("a");
                    var names = (from i in items select {|E128096:NameAsync()|}.Result).ToList();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenCallSitsInsideCatchFilter()
    {
        return VerifyNoFixAsync(
            """
            using System;
            using System.Threading.Tasks;
            class C
            {
                void M()
                {
                    async Task<string> NameAsync() => await Task.FromResult("a");
                    try
                    {
                        Console.WriteLine();
                    }
                    catch (Exception) when ({|E128096:NameAsync()|}.Result.Length > 0)
                    {
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenCallSitsInsideUnsafeBlock()
    {
        return VerifyNoFixAsync(
            """
            using System.Threading.Tasks;
            class C
            {
                void M()
                {
                    async Task<string> NameAsync() => await Task.FromResult("a");
                    unsafe
                    {
                        _ = {|E128096:NameAsync()|}.Result;
                    }
                }
            }
            """,
            new CodeFixTestOptions { AllowUnsafe = true });
    }
}
