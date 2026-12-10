using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class TimerOutsideTimeProviderAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenATimerUsesTheSystemClock()
    {
        return AnalyzerTestRunner.VerifyAsync<TimerOutsideTimeProviderAnalyzer>("""
                           using System.Threading;

                           class C
                           {
                               Timer M()
                               {
                                   return {|E128337:new Timer(_ => { }, null, 0, 1000)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheTimerComesFromTimeProvider()
    {
        return AnalyzerTestRunner.VerifyAsync<TimerOutsideTimeProviderAnalyzer>("""
                           using System;
                           using System.Threading;

                           class C
                           {
                               ITimer M()
                               {
                                   return TimeProvider.System.CreateTimer(_ => { }, null, TimeSpan.Zero, TimeSpan.FromSeconds(1));
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnotherTypeIsCreated()
    {
        return AnalyzerTestRunner.VerifyAsync<TimerOutsideTimeProviderAnalyzer>("""
                           using System;

                           class C
                           {
                               object M()
                               {
                                   return new object();
                               }
                           }
                           """);
    }
}
