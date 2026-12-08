using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class SemaphoreSlimReleaseCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<SemaphoreSlimReleaseAnalyzer, SemaphoreReleaseCodeFixProvider>(source, fixedCode);
    }

    private static Task VerifyNoFixAsync(string code)
    {
        return CodeFixTestRunner.NoFixAsync<SemaphoreSlimReleaseAnalyzer, SemaphoreReleaseCodeFixProvider>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_WrapsTheWaitAsyncAndReleasesInFinally()
    {
        return VerifyFixAsync(
            """
            using System.Threading;
            using System.Threading.Tasks;
            class C
            {
                private readonly SemaphoreSlim _sem = new(1, 1);
                async Task M()
                {
                    await {|E128175:_sem.WaitAsync()|};
                    await Task.Yield();
                }
            }
            """,
            """
            using System.Threading;
            using System.Threading.Tasks;
            class C
            {
                private readonly SemaphoreSlim _sem = new(1, 1);
                async Task M()
                {
                    await _sem.WaitAsync();
                    try
                    {
                        await Task.Yield();
                    }
                    finally
                    {
                        _sem.Release();
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_WrapsThePlainWaitAndReleasesInFinally()
    {
        return VerifyFixAsync(
            """
            using System.Threading;
            class C
            {
                private readonly SemaphoreSlim _sem = new(1, 1);
                void M()
                {
                    {|E128175:_sem.Wait()|};
                    DoWork();
                }

                private static void DoWork()
                {
                }
            }
            """,
            """
            using System.Threading;
            class C
            {
                private readonly SemaphoreSlim _sem = new(1, 1);
                void M()
                {
                    _sem.Wait();
                    try
                    {
                        DoWork();
                    }
                    finally
                    {
                        _sem.Release();
                    }
                }

                private static void DoWork()
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAPlainReleaseAlreadyFollowsTheWait()
    {
        return VerifyNoFixAsync("""
                                using System.Threading;
                                class C
                                {
                                    private readonly SemaphoreSlim _sem = new(1, 1);
                                    void M()
                                    {
                                        {|E128175:_sem.Wait()|};
                                        DoWork();
                                        _sem.Release();
                                    }

                                    private static void DoWork()
                                    {
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheWaitSitsInAnExpressionBodiedLambda()
    {
        return VerifyNoFixAsync("""
                                using System;
                                using System.Threading;
                                class C
                                {
                                    private readonly SemaphoreSlim _sem = new(1, 1);
                                    void M()
                                    {
                                        Action acquire = () => {|E128175:_sem.Wait()|};
                                        acquire();
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAGotoCrossesTheWrappedRegion()
    {
        return VerifyNoFixAsync("""
                                using System.Threading;
                                class C
                                {
                                    private readonly SemaphoreSlim _sem = new(1, 1);
                                    void M(bool jump)
                                    {
                                        {|E128175:_sem.Wait()|};
                                        if (jump)
                                        {
                                            goto skip;
                                        }

                                        DoWork();
                                        skip:
                                        DoWork();
                                    }

                                    private static void DoWork()
                                    {
                                    }
                                }
                                """);
    }
}
