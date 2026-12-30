using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class OceWhenTokenFilterCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<OceWhenTokenFilterAnalyzer, OceWhenTokenFilterCodeFixProvider>(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheCatchReturnsAFallback()
    {
        return CodeFixTestRunner.NoFixAsync<OceWhenTokenFilterAnalyzer, OceWhenTokenFilterCodeFixProvider>("""
            using System;
            using System.Threading;
            class C
            {
                int M(CancellationToken token)
                {
                    try
                    {
                        token.ThrowIfCancellationRequested();
                        return 1;
                    }
                    {|E128100:catch (OperationCanceledException) when (!token.IsCancellationRequested)|}
                    {
                        return 0;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenALaterCatchCanHandleTheException()
    {
        return CodeFixTestRunner.NoFixAsync<OceWhenTokenFilterAnalyzer, OceWhenTokenFilterCodeFixProvider>("""
            using System;
            using System.Threading;
            class C
            {
                int M(CancellationToken token)
                {
                    try
                    {
                        token.ThrowIfCancellationRequested();
                        return 1;
                    }
                    {|E128100:catch (OperationCanceledException) when (!token.IsCancellationRequested)|}
                    {
                        throw;
                    }
                    catch (OperationCanceledException)
                    {
                        return 0;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheTokenReceiverCanRunCode()
    {
        return CodeFixTestRunner.NoFixAsync<OceWhenTokenFilterAnalyzer, OceWhenTokenFilterCodeFixProvider>("""
            using System;
            using System.Threading;
            class C
            {
                CancellationToken GetToken() => default;

                void M(CancellationTokenSource source)
                {
                    try
                    {
                    }
                    {|E128100:catch (OperationCanceledException) when (!GetToken().IsCancellationRequested)|}
                    {
                        throw;
                    }

                    try
                    {
                    }
                    {|E128100:catch (OperationCanceledException) when (!source.Token.IsCancellationRequested)|}
                    {
                        throw;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NeverCanceledToken_FixedAroundNonEmptyTry()
    {
        return VerifyFixAsync(
            """
            using System;
            using System.Threading;
            class C
            {
                void M(Action work)
                {
                    try
                    {
                        work();
                    }
                    {|E128100:catch (OperationCanceledException) when (!CancellationToken.None.IsCancellationRequested)|}
                    {
                        throw;
                    }

                    try
                    {
                        work();
                    }
                    {|E128100:catch (OperationCanceledException) when (!default(CancellationToken).IsCancellationRequested)|}
                    {
                        throw;
                    }
                }
            }
            """,
            """
            using System;
            using System.Threading;
            class C
            {
                void M(Action work)
                {
                    try
                    {
                        work();
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }

                    try
                    {
                        work();
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NegatedTokenFilter_FixedByRemovingFilter()
    {
        return VerifyFixAsync(
            """
            using System;
            using System.Threading;
            class C
            {
                void M(CancellationToken token)
                {
                    try
                    {
                    }
                    {|E128100:catch (OperationCanceledException) when (!token.IsCancellationRequested)|}
                    {
                        throw;
                    }
                }
            }
            """,
            """
            using System;
            using System.Threading;
            class C
            {
                void M(CancellationToken token)
                {
                    try
                    {
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                }
            }
            """);
    }
}
