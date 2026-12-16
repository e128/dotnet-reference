using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class PlaceholderAwaitAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAwaitsArePlaceholdersAfterSynchronousWork()
    {
        return AnalyzerTestRunner.VerifyAsync<PlaceholderAwaitAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               void Work() { }

                               async Task M()
                               {
                                   Work();
                                   {|E128385:await Task.CompletedTask|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_OnceWhenEveryAwaitIsAPlaceholder()
    {
        return AnalyzerTestRunner.VerifyAsync<PlaceholderAwaitAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(bool flag)
                               {
                                   {|E128385:await Task.CompletedTask|};
                                   if (flag)
                                   {
                                       await Task.Delay(0);
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenDelayUsesCancellationTokenNone()
    {
        return AnalyzerTestRunner.VerifyAsync<PlaceholderAwaitAnalyzer>("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M()
                               {
                                   {|E128385:await Task.Delay(0, CancellationToken.None)|};
                                   System.Console.WriteLine();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenConfigureAwaitUsesNoneOptions()
    {
        return AnalyzerTestRunner.VerifyAsync<PlaceholderAwaitAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M()
                               {
                                   {|E128385:await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.None)|};
                                   System.Console.WriteLine();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenDelayIsZeroTimeSpanOrConstant()
    {
        return AnalyzerTestRunner.VerifyAsync<PlaceholderAwaitAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           class C
                           {
                               const int None = 0;

                               async Task M()
                               {
                                   M2();
                                   {|E128385:await Task.Delay(TimeSpan.Zero)|};
                               }

                               async Task N()
                               {
                                   M2();
                                   {|E128385:await Task.Delay(None)|};
                               }

                               void M2() { }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenValueTaskFromResultIsReturnedAfterWork()
    {
        return AnalyzerTestRunner.VerifyAsync<PlaceholderAwaitAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               async ValueTask<int> N(int value)
                               {
                                   var copy = value;
                                   return {|E128385:await ValueTask.FromResult(copy)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenPlaceholderIsInLambdaAndLocalFunction()
    {
        return AnalyzerTestRunner.VerifyAsync<PlaceholderAwaitAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           class C
                           {
                               void M()
                               {
                                   Func<Task> lambda = async () => {|E128385:await Task.CompletedTask|};
                                   async Task Local() => {|E128385:await Task.Delay(0)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheSingleAwaitIsOwnedByThePassThroughRule()
    {
        return AnalyzerTestRunner.VerifyAsync<PlaceholderAwaitAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M()
                               {
                                   await Task.CompletedTask;
                               }

                               async Task<int> N() => await Task.FromResult(1);
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnotherAwaitIsReal()
    {
        return AnalyzerTestRunner.VerifyAsync<PlaceholderAwaitAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M()
                               {
                                   await Task.CompletedTask;
                                   await Task.Delay(10);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenDelayHasATokenOrIsNonZeroOrComputed()
    {
        return AnalyzerTestRunner.VerifyAsync<PlaceholderAwaitAnalyzer>("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(int delay, CancellationToken cancellationToken)
                               {
                                   await Task.Delay(0, cancellationToken);
                                   await Task.Delay(1);
                                   await Task.Delay(delay);
                                   await Task.Delay(TimeSpan.FromSeconds(1));
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenConfigureAwaitForcesYielding()
    {
        return AnalyzerTestRunner.VerifyAsync<PlaceholderAwaitAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M()
                               {
                                   await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_InAsyncIteratorAndWithAsyncLoop()
    {
        return AnalyzerTestRunner.VerifyAsync<PlaceholderAwaitAnalyzer>("""
                           using System.Collections.Generic;
                           using System.Threading.Tasks;

                           class C
                           {
                               async IAsyncEnumerable<int> M()
                               {
                                   await Task.CompletedTask;
                                   yield return 1;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenConfigureAwaitBooleanIsTrue()
    {
        return AnalyzerTestRunner.VerifyAsync<PlaceholderAwaitAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               void Work() { }

                               async Task M()
                               {
                                   Work();
                                   {|E128385:await Task.CompletedTask.ConfigureAwait(true)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenDelayUsesDefaultCancellationToken()
    {
        return AnalyzerTestRunner.VerifyAsync<PlaceholderAwaitAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               void Work() { }

                               async Task M()
                               {
                                   Work();
                                   {|E128385:await Task.Delay(0, default)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenPlaceholderWrappedInParenthesesAndCast()
    {
        return AnalyzerTestRunner.VerifyAsync<PlaceholderAwaitAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               void Work() { }

                               async Task M()
                               {
                                   Work();
                                   {|E128385:await ((Task)Task.CompletedTask)|};
                               }

                               async Task N()
                               {
                                   Work();
                                   {|E128385:await (Task.CompletedTask).ConfigureAwait(false)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenConfigureAwaitArgumentIsNotConstant()
    {
        return AnalyzerTestRunner.VerifyAsync<PlaceholderAwaitAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(bool continueOnCapturedContext)
                               {
                                   await Task.CompletedTask.ConfigureAwait(continueOnCapturedContext);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForProjectLookalikePlaceholder()
    {
        return AnalyzerTestRunner.VerifyAsync<PlaceholderAwaitAnalyzer>("""
                           using System.Threading.Tasks;

                           namespace Lookalike
                           {
                               static class Placeholder
                               {
                                   public static Task CompletedTask => Task.CompletedTask;
                                   public static Task FromResult(int value) => Task.CompletedTask;
                               }

                               class C
                               {
                                   async Task M()
                                   {
                                       await Placeholder.CompletedTask;
                                       await Placeholder.FromResult(1);
                                   }
                               }
                           }
                           """);
    }
}
