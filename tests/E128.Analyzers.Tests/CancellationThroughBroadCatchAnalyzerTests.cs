using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class CancellationThroughBroadCatchAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenABroadCatchSwallowsCancellation()
    {
        return AnalyzerTestRunner.VerifyAsync<CancellationThroughBroadCatchAnalyzer>("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(CancellationToken token)
                               {
                                   try
                                   {
                                       await WorkAsync(token);
                                   }
                                   {|E128330:catch|} (Exception)
                                   {
                                   }
                               }

                               static Task WorkAsync(CancellationToken token) => Task.CompletedTask;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAPrecedingCancellationCatchRethrows()
    {
        return AnalyzerTestRunner.VerifyAsync<CancellationThroughBroadCatchAnalyzer>("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(CancellationToken token)
                               {
                                   try
                                   {
                                       await WorkAsync(token);
                                   }
                                   catch (OperationCanceledException)
                                   {
                                       throw;
                                   }
                                   catch (Exception)
                                   {
                                   }
                               }

                               static Task WorkAsync(CancellationToken token) => Task.CompletedTask;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheFilterExcludesCancellation()
    {
        return AnalyzerTestRunner.VerifyAsync<CancellationThroughBroadCatchAnalyzer>("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(CancellationToken token)
                               {
                                   try
                                   {
                                       await WorkAsync(token);
                                   }
                                   catch (Exception ex) when (ex is not OperationCanceledException)
                                   {
                                   }
                               }

                               static Task WorkAsync(CancellationToken token) => Task.CompletedTask;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCatchRethrows()
    {
        return AnalyzerTestRunner.VerifyAsync<CancellationThroughBroadCatchAnalyzer>("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(CancellationToken token)
                               {
                                   try
                                   {
                                       await WorkAsync(token);
                                   }
                                   catch (Exception)
                                   {
                                       throw;
                                   }
                               }

                               static Task WorkAsync(CancellationToken token) => Task.CompletedTask;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheTryBlockHasNoToken()
    {
        return AnalyzerTestRunner.VerifyAsync<CancellationThroughBroadCatchAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M()
                               {
                                   try
                                   {
                                       await WorkAsync();
                                   }
                                   catch (Exception)
                                   {
                                   }
                               }

                               static Task WorkAsync() => Task.CompletedTask;
                           }
                           """);
    }
}
