using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ProcessWaitWithoutKillAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_LocalWaitWithoutKill()
    {
        return AnalyzerTestRunner.VerifyAsync<ProcessWaitWithoutKillAnalyzer>("""
                           using System.Diagnostics;
                           using System.Threading;
                           using System.Threading.Tasks;
                           class C
                           {
                               async Task M(CancellationToken token)
                               {
                                   using var process = new Process();
                                   process.Start();
                                   await {|E128367:process.WaitForExitAsync(token)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_FieldWaitWithoutKill()
    {
        return AnalyzerTestRunner.VerifyAsync<ProcessWaitWithoutKillAnalyzer>("""
                           using System.Diagnostics;
                           using System.Threading;
                           using System.Threading.Tasks;
                           class C
                           {
                               private readonly Process _process = new Process();

                               async Task M(CancellationToken token)
                               {
                                   await {|E128367:_process.WaitForExitAsync(token)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenDifferentProcessIsKilled()
    {
        return AnalyzerTestRunner.VerifyAsync<ProcessWaitWithoutKillAnalyzer>("""
                           using System.Diagnostics;
                           using System.Threading;
                           using System.Threading.Tasks;
                           class C
                           {
                               async Task M(CancellationToken token)
                               {
                                   using var first = new Process();
                                   using var second = new Process();
                                   second.Kill();
                                   await {|E128367:first.WaitForExitAsync(token)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_KillCalledOnReceiver()
    {
        return AnalyzerTestRunner.VerifyAsync<ProcessWaitWithoutKillAnalyzer>("""
                           using System;
                           using System.Diagnostics;
                           using System.Threading;
                           using System.Threading.Tasks;
                           class C
                           {
                               async Task M(CancellationToken token)
                               {
                                   using var process = new Process();
                                   process.Start();
                                   try
                                   {
                                       await process.WaitForExitAsync(token);
                                   }
                                   catch (OperationCanceledException)
                                   {
                                       process.Kill(true);
                                       throw;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_KillCalledThroughConditionalAccess()
    {
        return AnalyzerTestRunner.VerifyAsync<ProcessWaitWithoutKillAnalyzer>("""
                           using System;
                           using System.Diagnostics;
                           using System.Threading;
                           using System.Threading.Tasks;
                           class C
                           {
                               async Task M(CancellationToken token)
                               {
                                   using var process = new Process();
                                   process.Start();
                                   try
                                   {
                                       await process.WaitForExitAsync(token);
                                   }
                                   catch (OperationCanceledException)
                                   {
                                       process?.Kill(true);
                                       throw;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WaitUsesCancellationTokenNone()
    {
        return AnalyzerTestRunner.VerifyAsync<ProcessWaitWithoutKillAnalyzer>("""
                           using System.Diagnostics;
                           using System.Threading;
                           using System.Threading.Tasks;
                           class C
                           {
                               async Task M()
                               {
                                   using var process = new Process();
                                   await process.WaitForExitAsync(CancellationToken.None);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WaitHasNoToken()
    {
        return AnalyzerTestRunner.VerifyAsync<ProcessWaitWithoutKillAnalyzer>("""
                           using System.Diagnostics;
                           using System.Threading.Tasks;
                           class C
                           {
                               async Task M()
                               {
                                   using var process = new Process();
                                   await process.WaitForExitAsync();
                               }
                           }
                           """);
    }
}
