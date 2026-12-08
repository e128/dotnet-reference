using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class AsyncLambdaVoidDelegateAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAsyncLambdaPassedToActionParameter()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncLambdaVoidDelegateAnalyzer>("""
                           using System;

                           class C
                           {
                               void F(Action action) { }

                               void T()
                               {
                                   F({|E128310:async () => { }|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAsyncLambdaHasOneParenthesizedParameter()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncLambdaVoidDelegateAnalyzer>("""
                           using System;

                           class C
                           {
                               void F(Action<object> action) { }

                               void T()
                               {
                                   F({|E128310:async (x) => { }|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAsyncLambdaHasOneBareParameter()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncLambdaVoidDelegateAnalyzer>("""
                           using System;

                           class C
                           {
                               void F(Action<object> action) { }

                               void T()
                               {
                                   F({|E128310:async x => { }|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAsyncLambdaHasTypedParameter()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncLambdaVoidDelegateAnalyzer>("""
                           using System;

                           class C
                           {
                               void F(Action<object> action) { }

                               void T()
                               {
                                   F({|E128310:async (object x) => { }|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAsyncLambdaAssignedToActionVariable()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncLambdaVoidDelegateAnalyzer>("""
                           using System;

                           class C
                           {
                               void F()
                               {
                                   Action action = {|E128310:async () => { }|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAsyncLambdaAssignedToActionOfObject()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncLambdaVoidDelegateAnalyzer>("""
                           using System;

                           class C
                           {
                               void F()
                               {
                                   Action<object> action = {|E128310:async (x) => { }|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAsyncLambdaUsedAsEventHandler()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncLambdaVoidDelegateAnalyzer>("""
                           using System;

                           class C
                           {
                               class MyEventArgs : EventArgs { }

                               void F()
                               {
                                   EventHandler first = {|E128310:async (sender, e) => { }|};
                                   EventHandler<MyEventArgs> second = {|E128310:async (sender, e) => { }|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAsyncAnonymousMethodPassedToActionParameter()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncLambdaVoidDelegateAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           class C
                           {
                               void F(Action action) { }

                               void T()
                               {
                                   F({|E128310:async delegate { await Task.Yield(); }|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAsyncLambdaSubscribesToEvent()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncLambdaVoidDelegateAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           class C
                           {
                               event EventHandler Changed;

                               void T()
                               {
                                   Changed += {|E128310:async (s, e) => await Task.Yield()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAsyncLambdaConvertsToFuncOfTask()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncLambdaVoidDelegateAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           class C
                           {
                               void F(Func<Task> action) { }

                               void T()
                               {
                                   F(async () => await Task.Yield());
                                   Func<Task<int>> typed = async () => 1;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLambdaIsSynchronous()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncLambdaVoidDelegateAnalyzer>("""
                           using System;

                           class C
                           {
                               void F(Action action) { }

                               void T()
                               {
                                   F(() => { });
                                   F(delegate { });
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAsyncLambdaHasNaturalType()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncLambdaVoidDelegateAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               void T()
                               {
                                   var work = async () => await Task.Yield();
                               }
                           }
                           """);
    }
}
