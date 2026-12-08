using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ThreadAssertionInAsyncMethodAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<ThreadAssertionInAsyncMethodAnalyzer>(
            code,
            options: VsThreading101To110Stubs.Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAsyncMethodAsserts()
    {
        return VerifyAsync("""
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
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTaskReturningNonAsyncMethodAsserts()
    {
        return VerifyAsync("""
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
    public Task Reports_WhenAsyncAnonymousMethodInsideVoidMethodAsserts()
    {
        return VerifyAsync("""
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
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTaskReturningLambdaInsideVoidMethodAsserts()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.VisualStudio.Shell;

                           class Test
                           {
                               void Foo()
                               {
                                   Task.Run<int>(() =>
                                   {
                                       ThreadHelper.{|E128317:ThrowIfNotOnUIThread|}();
                                       return Task.FromResult(1);
                                   });
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenJoinableTaskContextVerifyRunsInAsyncMethod()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.VisualStudio.Threading;

                           class Test
                           {
                               JoinableTaskContext context;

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
    public Task Silent_WhenVoidNonAsyncMethodAsserts()
    {
        return VerifyAsync("""
                           using Microsoft.VisualStudio.Shell;

                           class Test
                           {
                               void Foo()
                               {
                                   ThreadHelper.ThrowIfNotOnUIThread();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenVoidAnonymousMethodInsideAsyncMethodAsserts()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.VisualStudio.Shell;

                           class Test
                           {
                               async Task Foo()
                               {
                                   await Task.Run(delegate
                                   {
                                       ThreadHelper.ThrowIfNotOnUIThread();
                                   });
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenIntReturningLambdaInsideVoidMethodAsserts()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.VisualStudio.Shell;

                           class Test
                           {
                               void Foo()
                               {
                                   Task.Run(() =>
                                   {
                                       ThreadHelper.ThrowIfNotOnUIThread();
                                       return 1;
                                   });
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenSynchronousLocalFunctionInsideAsyncMethodAsserts()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.VisualStudio.Shell;

                           class Test
                           {
                               async Task Foo()
                               {
                                   Inner();
                                   await Task.Yield();

                                   void Inner()
                                   {
                                       ThreadHelper.ThrowIfNotOnUIThread();
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenThreadCheckIsNotAnAssertion()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.VisualStudio.Shell;

                           class Test
                           {
                               async Task Foo()
                               {
                                   var onUiThread = ThreadHelper.CheckAccess();
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenSwitchReplacesAssertion()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.VisualStudio.Shell;

                           class Test
                           {
                               async Task Foo()
                               {
                                   await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenConfigurationFileAddsAssertingMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<ThreadAssertionInAsyncMethodAnalyzer>(
            """
            using System.Threading.Tasks;

            namespace Contoso
            {
                class Affinity
                {
                    public static void Require() { }
                }

                class Test
                {
                    async Task FooAsync()
                    {
                        Affinity.{|E128317:Require|}();
                        await Task.Yield();
                    }
                }
            }
            """,
            options: new AnalyzerTestOptions
            {
                AdditionalFiles =
                [
                    ("vs-threading.MainThreadAssertingMethods.1.txt", "[Contoso.Affinity]::Require\n")
                ]
            });
    }
}
