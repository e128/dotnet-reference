using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class UnlinkedTimeoutTokenAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<UnlinkedTimeoutTokenAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_TimeoutSourceTokenPassedToAwaitedCall()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;

                           class C
                           {
                               static async Task SaveAsync(CancellationToken cancellationToken, TimeSpan timeout)
                               {
                                   using var timeoutCts = {|E128424:new CancellationTokenSource(timeout)|};
                                   await Task.Delay(1, timeoutCts.Token);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_SourceStoppedWithCancelAfter()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;

                           class C
                           {
                               static async Task SaveAsync(CancellationToken cancellationToken, TimeSpan timeout)
                               {
                                   using var timeoutCts = {|E128424:new CancellationTokenSource()|};
                                   timeoutCts.CancelAfter(timeout);
                                   await Task.Delay(1, timeoutCts.Token);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTokenIsAliasedInALocal()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;

                           class C
                           {
                               static async Task SaveAsync(CancellationToken cancellationToken, TimeSpan timeout)
                               {
                                   using var timeoutCts = {|E128424:new CancellationTokenSource(timeout)|};
                                   var token = timeoutCts.Token;
                                   await Task.Delay(1, token);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_InLocalFunctionWithItsOwnCallerToken()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;

                           class C
                           {
                               static async Task Outer(CancellationToken cancellationToken, TimeSpan timeout)
                               {
                                   async Task Inner(CancellationToken token)
                                   {
                                       using var timeoutCts = {|E128424:new CancellationTokenSource(timeout)|};
                                       await Task.Delay(1, timeoutCts.Token);
                                   }

                                   await Inner(cancellationToken);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLinkedSourceOmitsTheCallerToken()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;

                           class C
                           {
                               static async Task SaveAsync(CancellationToken cancellationToken, TimeSpan timeout)
                               {
                                   using var timeoutCts = {|E128424:new CancellationTokenSource(timeout)|};
                                   var otherToken = CancellationToken.None;
                                   using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(otherToken, timeoutCts.Token);
                                   await Task.Delay(1, linkedCts.Token);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenLinkedSourceIncludesTheCallerToken()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;

                           class C
                           {
                               static async Task SaveAsync(CancellationToken cancellationToken, TimeSpan timeout)
                               {
                                   using var timeoutCts = new CancellationTokenSource(timeout);
                                   using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);
                                   await Task.Delay(1, linkedCts.Token);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenMethodHasNoCallerTokenParameter()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;

                           class C
                           {
                               static async Task SaveAsync(TimeSpan timeout)
                               {
                                   using var timeoutCts = new CancellationTokenSource(timeout);
                                   await Task.Delay(1, timeoutCts.Token);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenTimeoutTokenDoesNotReachAnAwaitedCall()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;

                           class C
                           {
                               static async Task SaveAsync(CancellationToken cancellationToken, TimeSpan timeout)
                               {
                                   using var timeoutCts = new CancellationTokenSource(timeout);
                                   var token = timeoutCts.Token;
                                   await Task.Delay(1, cancellationToken);
                                   _ = token;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenSourceIsNotATimeoutSource()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;

                           class C
                           {
                               static async Task SaveAsync(CancellationToken cancellationToken)
                               {
                                   using var cts = new CancellationTokenSource();
                                   await Task.Delay(1, cts.Token);
                               }
                           }
                           """);
    }
}
