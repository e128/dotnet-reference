using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ThreadAssertionInAsyncMethodCodeFixTests
{
    private static CodeFixTestOptions Options { get; } = CodeFixTestRunner.StrictWarnings with
    {
        FixAllIterations = 1,
        Sources = [VsThreading101To110Stubs.Source]
    };

    private static CodeFixTestOptions NoFixOptions { get; } = CodeFixTestRunner.StrictWarnings with
    {
        Sources = [VsThreading101To110Stubs.Source]
    };

    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<ThreadAssertionInAsyncMethodAnalyzer, ThreadAssertionInAsyncMethodCodeFixProvider>(
            source,
            fixedCode,
            options: Options);
    }

    private static Task VerifyNoFixAsync(string source)
    {
        return CodeFixTestRunner.NoFixAsync<ThreadAssertionInAsyncMethodAnalyzer, ThreadAssertionInAsyncMethodCodeFixProvider>(
            source,
            NoFixOptions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_SwitchesToMainThread_WhenAsyncMethodAsserts()
    {
        const string source = """
                              using System.Threading.Tasks;
                              using Microsoft.VisualStudio.Shell;

                              class Test
                              {
                                  async Task FooAsync()
                                  {
                                      ThreadHelper.{|E128317:ThrowIfNotOnUIThread|}();
                                      await Task.Yield();
                                  }
                              }
                              """;

        const string fixedCode = """
                                 using System.Threading.Tasks;
                                 using Microsoft.VisualStudio.Shell;

                                 class Test
                                 {
                                     async Task FooAsync()
                                     {
                                         await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                                         await Task.Yield();
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_ReusesCancellationToken_WhenMethodHasOneParameter()
    {
        const string source = """
                              using System.Threading;
                              using System.Threading.Tasks;
                              using Microsoft.VisualStudio.Shell;

                              class Test
                              {
                                  async Task FooAsync(CancellationToken ct)
                                  {
                                      ThreadHelper.{|E128317:ThrowIfNotOnUIThread|}();
                                      await Task.Yield();
                                  }
                              }
                              """;

        const string fixedCode = """
                                 using System.Threading;
                                 using System.Threading.Tasks;
                                 using Microsoft.VisualStudio.Shell;

                                 class Test
                                 {
                                     async Task FooAsync(CancellationToken ct)
                                     {
                                         await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(ct);
                                         await Task.Yield();
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_SwitchesInsideAsyncAnonymousMethod()
    {
        const string source = """
                              using System.Threading.Tasks;
                              using Microsoft.VisualStudio.Shell;

                              class Test
                              {
                                  void Foo()
                                  {
                                      Task.Run(async delegate
                                      {
                                          ThreadHelper.{|E128317:ThrowIfNotOnUIThread|}();
                                          await Task.Yield();
                                      });
                                  }
                              }
                              """;

        const string fixedCode = """
                                 using System.Threading.Tasks;
                                 using Microsoft.VisualStudio.Shell;

                                 class Test
                                 {
                                     void Foo()
                                     {
                                         Task.Run(async delegate
                                         {
                                             await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                                             await Task.Yield();
                                         });
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_ReusesEnclosingMethodCancellationToken_InsideAsyncAnonymousMethod()
    {
        const string source = """
                              using System.Threading;
                              using System.Threading.Tasks;
                              using Microsoft.VisualStudio.Shell;

                              class Test
                              {
                                  void Foo(CancellationToken ct)
                                  {
                                      Task.Run(async delegate
                                      {
                                          ThreadHelper.{|E128317:ThrowIfNotOnUIThread|}();
                                          await Task.Yield();
                                      });
                                  }
                              }
                              """;

        const string fixedCode = """
                                 using System.Threading;
                                 using System.Threading.Tasks;
                                 using Microsoft.VisualStudio.Shell;

                                 class Test
                                 {
                                     void Foo(CancellationToken ct)
                                     {
                                         Task.Run(async delegate
                                         {
                                             await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(ct);
                                             await Task.Yield();
                                         });
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_OmitsToken_WhenSeveralTokensAreInScope()
    {
        const string source = """
                              using System.Threading;
                              using System.Threading.Tasks;
                              using Microsoft.VisualStudio.Shell;

                              class Test
                              {
                                  async Task FooAsync(CancellationToken first, CancellationToken second)
                                  {
                                      ThreadHelper.{|E128317:ThrowIfNotOnUIThread|}();
                                      await Task.Yield();
                                  }
                              }
                              """;

        const string fixedCode = """
                                 using System.Threading;
                                 using System.Threading.Tasks;
                                 using Microsoft.VisualStudio.Shell;

                                 class Test
                                 {
                                     async Task FooAsync(CancellationToken first, CancellationToken second)
                                     {
                                         await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                                         await Task.Yield();
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenMethodIsTaskReturningButNotAsync()
    {
        return VerifyNoFixAsync("""
                                using System.Threading.Tasks;
                                using Microsoft.VisualStudio.Shell;

                                class Test
                                {
                                    Task<int> FooAsync()
                                    {
                                        ThreadHelper.{|E128317:ThrowIfNotOnUIThread|}();
                                        return Task.FromResult(1);
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAssertionIsJoinableTaskContextVerify()
    {
        return VerifyNoFixAsync("""
                                using System.Threading.Tasks;
                                using Microsoft.VisualStudio.Threading;

                                class Test
                                {
                                    JoinableTaskContext context = new();

                                    async Task FooAsync()
                                    {
                                        context.{|E128317:VerifyIsOnMainThread|}();
                                        await Task.Yield();
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAssertionIsNotAStatement()
    {
        return VerifyNoFixAsync("""
                                using System;
                                using System.Threading.Tasks;
                                using Microsoft.VisualStudio.Shell;

                                class Test
                                {
                                    async Task FooAsync()
                                    {
                                        await Task.Run(async () => ThreadHelper.{|E128317:ThrowIfNotOnUIThread|}());
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAssertionSitsInsideLockStatement()
    {
        return VerifyNoFixAsync(
            """
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Shell;

            class Test
            {
                private readonly object _gate = new();

                async Task FooAsync()
                {
                    lock (_gate)
                    {
                        ThreadHelper.{|E128317:ThrowIfNotOnUIThread|}();
                    }

                    await Task.Yield();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAssertionSitsInsideUnsafeBlock()
    {
        return CodeFixTestRunner.NoFixAsync<ThreadAssertionInAsyncMethodAnalyzer, ThreadAssertionInAsyncMethodCodeFixProvider>(
            """
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Shell;

            class Test
            {
                async Task FooAsync()
                {
                    unsafe
                    {
                        ThreadHelper.{|E128317:ThrowIfNotOnUIThread|}();
                    }

                    await Task.Yield();
                }
            }
            """,
            NoFixOptions with { AllowUnsafe = true });
    }
}
