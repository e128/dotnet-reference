using System.Threading.Tasks;
using E128.Analyzers.Design;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class SyncOverAsyncCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<SyncOverAsyncAnalyzer, SyncOverAsyncCodeFixProvider>(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReplacesTaskResult_WithAwait()
    {
        const string source = """
                              using System.Threading.Tasks;
                              class C
                              {
                                  int M()
                                  {
                                      var task = Task.FromResult(42);
                                      return {|E128008:task.Result|};
                                  }
                              }
                              """;

        const string fixedCode = """
                                 using System.Threading.Tasks;
                                 class C
                                 {
                                     async Task<int> M()
                                     {
                                         var task = Task.FromResult(42);
                                         return await task;
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReplacesGetAwaiterGetResult_WithAwait()
    {
        const string source = """
                              using System.Threading.Tasks;
                              class C
                              {
                                  int M()
                                  {
                                      var task = Task.FromResult(42);
                                      return task.{|E128008:GetAwaiter|}().GetResult();
                                  }
                              }
                              """;

        const string fixedCode = """
                                 using System.Threading.Tasks;
                                 class C
                                 {
                                     async Task<int> M()
                                     {
                                         var task = Task.FromResult(42);
                                         return await task;
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_PromotesVoidMethod_ToAsyncTask()
    {
        const string source = """
                              using System.Threading.Tasks;
                              class C
                              {
                                  void M()
                                  {
                                      var task = Task.FromResult(42);
                                      _ = {|E128008:task.Result|};
                                  }
                              }
                              """;

        const string fixedCode = """
                                 using System.Threading.Tasks;
                                 class C
                                 {
                                     async Task M()
                                     {
                                         var task = Task.FromResult(42);
                                         _ = await task;
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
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
                                      var task = System.Threading.Tasks.Task.FromResult(42);
                                      _ = {|E128008:task.Result|};
                                  }
                              }
                              """;

        const string fixedCode = """
                                 using System.Threading.Tasks;

                                 class C
                                 {
                                     async Task M()
                                     {
                                         var task = System.Threading.Tasks.Task.FromResult(42);
                                         _ = await task;
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_OffersNoFix_WhenInsideALambda()
    {
        // A lambda cannot take the async modifier from this fix, so an await there does not compile.
        return VerifyNoFixAsync("""
                                using System;
                                using System.Threading.Tasks;

                                class C
                                {
                                    Func<int> M()
                                    {
                                        var task = Task.FromResult(42);
                                        return () => {|E128008:task.Result|};
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_OffersNoFix_WhenInsideAPropertyAccessor()
    {
        // A property accessor cannot take the async modifier from this fix either.
        return VerifyNoFixAsync("""
                                using System.Threading.Tasks;

                                class C
                                {
                                    private readonly Task<int> _task = Task.FromResult(42);
                                    int Value => {|E128008:_task.Result|};
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ParenthesizesAwait_WhenResultFeedsMemberAccess()
    {
        const string source = """
                              using System.Threading.Tasks;
                              class C
                              {
                                  string M()
                                  {
                                      var task = Task.FromResult(42);
                                      return {|E128008:task.Result|}.ToString();
                                  }
                              }
                              """;

        const string fixedCode = """
                                 using System.Threading.Tasks;
                                 class C
                                 {
                                     async Task<string> M()
                                     {
                                         var task = Task.FromResult(42);
                                         return (await task).ToString();
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ParenthesizesAwait_WhenGetResultFeedsIndexer()
    {
        const string source = """
                              using System.Threading.Tasks;
                              class C
                              {
                                  int M()
                                  {
                                      var task = Task.FromResult(new[] { 1, 2 });
                                      return task.{|E128008:GetAwaiter|}().GetResult()[0];
                                  }
                              }
                              """;

        const string fixedCode = """
                                 using System.Threading.Tasks;
                                 class C
                                 {
                                     async Task<int> M()
                                     {
                                         var task = Task.FromResult(new[] { 1, 2 });
                                         return (await task)[0];
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    private static Task VerifyNoFixAsync(string code)
    {
        return CodeFixTestRunner.NoFixAsync<SyncOverAsyncAnalyzer, SyncOverAsyncCodeFixProvider>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenResultSitsInsideLockStatement()
    {
        return VerifyNoFixAsync(
            """
            using System.Threading.Tasks;
            class C
            {
                private readonly object _gate = new();

                int M(Task<int> task)
                {
                    lock (_gate)
                    {
                        return {|E128008:task.Result|};
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenResultSitsInsideQueryExpression()
    {
        return VerifyNoFixAsync(
            """
            using System.Linq;
            using System.Threading.Tasks;
            class C
            {
                int M(Task<int>[] tasks)
                {
                    return (from t in tasks select {|E128008:t.Result|}).Sum();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenResultSitsInsideCatchFilter()
    {
        return VerifyNoFixAsync(
            """
            using System;
            using System.Threading.Tasks;
            class C
            {
                void M(Task<int> task)
                {
                    try
                    {
                        Console.WriteLine();
                    }
                    catch (Exception) when ({|E128008:task.Result|} > 0)
                    {
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoDiagnostic_WhenGetAwaiterIsNotFollowedByGetResult()
    {
        return VerifyNoFixAsync(
            """
            using System;
            using System.Threading.Tasks;
            class C
            {
                void M(Task task, Action callback)
                {
                    task.GetAwaiter().OnCompleted(callback);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoDiagnostic_WhenGetAwaiterIsReadForIsCompleted()
    {
        return VerifyNoFixAsync(
            """
            using System.Threading.Tasks;
            class C
            {
                bool M(Task task)
                {
                    return task.GetAwaiter().IsCompleted;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenMethodImplicitlyImplementsAnInterface()
    {
        return VerifyNoFixAsync(
            """
            using System.Threading.Tasks;
            interface IReader
            {
                int Read(Task<int> task);

                Task<int> ReadAsync(Task<int> task);
            }
            class C : IReader
            {
                public int Read(Task<int> task)
                {
                    return {|E128008:task.Result|};
                }

                public Task<int> ReadAsync(Task<int> task) => task;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenMethodHasAnOutParameter()
    {
        return VerifyNoFixAsync(
            """
            using System.Threading.Tasks;
            class C
            {
                void M(Task<int> task, out int value)
                {
                    value = {|E128008:task.Result|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenMethodIsAnIterator()
    {
        return VerifyNoFixAsync(
            """
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class C
            {
                IEnumerable<int> M(Task<int> task)
                {
                    yield return {|E128008:task.Result|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenMethodAlreadyReturnsATaskWithoutAsync()
    {
        return VerifyNoFixAsync(
            """
            using System.Threading.Tasks;
            class C
            {
                Task<int> M(Task<int> task)
                {
                    var value = {|E128008:task.Result|};
                    return Task.FromResult(value);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenMethodReturnsAFullyQualifiedTask()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                System.Threading.Tasks.Task<int> M(System.Threading.Tasks.Task<int> task)
                {
                    var value = {|E128008:task.Result|};
                    return System.Threading.Tasks.Task.FromResult(value);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenResultSitsInsideUnsafeBlock()
    {
        return CodeFixTestRunner.NoFixAsync<SyncOverAsyncAnalyzer, SyncOverAsyncCodeFixProvider>(
            """
            using System.Threading.Tasks;
            class C
            {
                int M(Task<int> task)
                {
                    unsafe
                    {
                        return {|E128008:task.Result|};
                    }
                }
            }
            """,
            new CodeFixTestOptions { AllowUnsafe = true });
    }
}
