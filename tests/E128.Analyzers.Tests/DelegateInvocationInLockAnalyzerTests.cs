using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DelegateInvocationInLockAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenADelegateRunsInsideALock()
    {
        return AnalyzerTestRunner.VerifyAsync<DelegateInvocationInLockAnalyzer>("""
                           using System;

                           class C
                           {
                               private readonly object _gate = new();

                               void M(Action callback)
                               {
                                   lock (_gate)
                                   {
                                       {|E128332:callback()|};
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnEventRunsInsideALock()
    {
        return AnalyzerTestRunner.VerifyAsync<DelegateInvocationInLockAnalyzer>("""
                           using System;

                           class C
                           {
                               private readonly object _gate = new();

                               event EventHandler? Changed;

                               void M()
                               {
                                   lock (_gate)
                                   {
                                       {|E128332:Changed?.Invoke(this, EventArgs.Empty)|};
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheDelegateRunsAfterTheLock()
    {
        return AnalyzerTestRunner.VerifyAsync<DelegateInvocationInLockAnalyzer>("""
                           using System;

                           class C
                           {
                               private readonly object _gate = new();

                               void M(Action callback)
                               {
                                   lock (_gate)
                                   {
                                       _ = this;
                                   }

                                   callback();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAMethodRunsInsideALock()
    {
        return AnalyzerTestRunner.VerifyAsync<DelegateInvocationInLockAnalyzer>("""
                           using System;

                           class C
                           {
                               private readonly object _gate = new();

                               void M()
                               {
                                   lock (_gate)
                                   {
                                       Compute();
                                   }
                               }

                               void Compute()
                               {
                               }
                           }
                           """);
    }
}
