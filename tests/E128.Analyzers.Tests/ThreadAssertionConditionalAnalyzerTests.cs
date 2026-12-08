using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ThreadAssertionConditionalAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<ThreadAssertionConditionalAnalyzer>(
            code,
            options: VsThreading101To110Stubs.Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAssertionSitsInIfBlock()
    {
        return VerifyAsync("""
                           using Microsoft.VisualStudio.Shell;

                           class Test
                           {
                               bool check;

                               void F()
                               {
                                   if (check)
                                   {
                                       ThreadHelper.{|E128316:ThrowIfNotOnUIThread|}();
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAssertionSitsInElseBranch()
    {
        return VerifyAsync("""
                           using Microsoft.VisualStudio.Shell;

                           class Test
                           {
                               bool check;

                               void F()
                               {
                                   if (check)
                                   {
                                   }
                                   else
                                   {
                                       ThreadHelper.{|E128316:ThrowIfNotOnUIThread|}();
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAssertionSitsInIfBlockInsideLambda()
    {
        return VerifyAsync("""
                           using System;
                           using Microsoft.VisualStudio.Shell;

                           class Test
                           {
                               bool check;

                               void F()
                               {
                                   Action action = () =>
                                   {
                                       if (check)
                                       {
                                           ThreadHelper.{|E128316:ThrowIfNotOnUIThread|}();
                                       }
                                   };
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAssertionSitsInWhileBlock()
    {
        return VerifyAsync("""
                           using Microsoft.VisualStudio.Shell;

                           class Test
                           {
                               bool check;

                               void F()
                               {
                                   while (check)
                                   {
                                       ThreadHelper.{|E128316:ThrowIfNotOnUIThread|}();
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAssertionSitsInForBlock()
    {
        return VerifyAsync("""
                           using Microsoft.VisualStudio.Shell;

                           class Test
                           {
                               void F()
                               {
                                   for (int i = 0; false; i++)
                                   {
                                       ThreadHelper.{|E128316:ThrowIfNotOnUIThread|}();
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenJoinableTaskContextVerifyIsConditional()
    {
        return VerifyAsync("""
                           using Microsoft.VisualStudio.Threading;

                           class Test
                           {
                               JoinableTaskContext context;
                               bool check;

                               void F()
                               {
                                   if (check)
                                   {
                                       context.{|E128316:VerifyIsOnMainThread|}();
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThreadCheckIsPassedToDebugAssert()
    {
        return VerifyAsync("""
                           using System.Diagnostics;
                           using Microsoft.VisualStudio.Shell;

                           class Test
                           {
                               void F()
                               {
                                   Debug.Assert(ThreadHelper.{|E128316:CheckAccess|}());
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThreadCheckIsPassedToConditionalMethod()
    {
        return VerifyAsync("""
                           using System;
                           using System.Diagnostics;
                           using Microsoft.VisualStudio.Shell;

                           class Test
                           {
                               void F()
                               {
                                   ThrowIfNot(ThreadHelper.{|E128316:CheckAccess|}());
                               }

                               [Conditional("DEBUG")]
                               private void ThrowIfNot(bool expr)
                               {
                                   if (!expr) throw new InvalidOperationException();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAssertionIsUnconditional()
    {
        return VerifyAsync("""
                           using Microsoft.VisualStudio.Shell;

                           class Test
                           {
                               void F()
                               {
                                   ThreadHelper.ThrowIfNotOnUIThread();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAssertionSitsInDelegateHostedInsideIfBlock()
    {
        return VerifyAsync("""
                           using System;
                           using Microsoft.VisualStudio.Shell;

                           class Test
                           {
                               bool check;

                               void F()
                               {
                                   if (check)
                                   {
                                       Action action = () => ThreadHelper.ThrowIfNotOnUIThread();
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAssertionSitsInDoWhileBlock()
    {
        return VerifyAsync("""
                           using Microsoft.VisualStudio.Shell;

                           class Test
                           {
                               void F()
                               {
                                   do
                                   {
                                       ThreadHelper.ThrowIfNotOnUIThread();
                                   }
                                   while (false);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenThreadCheckSitsInIfCondition()
    {
        return VerifyAsync("""
                           using Microsoft.VisualStudio.Shell;

                           class Test
                           {
                               void F()
                               {
                                   if (ThreadHelper.CheckAccess())
                                   {
                                   }

                                   while (ThreadHelper.CheckAccess())
                                   {
                                       break;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenThreadCheckIsPassedToOrdinaryMethod()
    {
        return VerifyAsync("""
                           using System;
                           using Microsoft.VisualStudio.Shell;

                           class Test
                           {
                               void F()
                               {
                                   Check(ThreadHelper.CheckAccess());
                               }

                               private void Check(bool expr)
                               {
                                   if (!expr) throw new InvalidOperationException();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMethodBelongsToAnotherType()
    {
        return VerifyAsync("""
                           class ThreadHelper
                           {
                               public static void ThrowIfNotOnUIThread() { }
                           }

                           class Test
                           {
                               bool check;

                               void F()
                               {
                                   if (check)
                                   {
                                       ThreadHelper.ThrowIfNotOnUIThread();
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenConfigurationFileAddsAssertingMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<ThreadAssertionConditionalAnalyzer>(
            """
            namespace Contoso
            {
                class Affinity
                {
                    public static void Require() { }
                }

                class Test
                {
                    bool check;

                    void F()
                    {
                        if (check)
                        {
                            Affinity.{|E128316:Require|}();
                        }
                    }
                }
            }
            """,
            options: new AnalyzerTestOptions
            {
                AdditionalFiles =
                [
                    ("vs-threading.MainThreadAssertingMethods.txt", "# custom\n[Contoso.Affinity]::Require\n")
                ]
            });
    }
}
