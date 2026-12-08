using System.Threading.Tasks;
using E128.Analyzers.Design;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class AsyncVoidEventOrLocalFunctionAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenEventHandlerIsAsyncVoid()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncVoidEventOrLocalFunctionAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           class C
                           {
                               async void {|E128309:OnClick|}(object sender, EventArgs e)
                               {
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenEventHandlerUsesDerivedEventArgs()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncVoidEventOrLocalFunctionAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           sealed class CustomEventArgs : EventArgs { }

                           class C
                           {
                               async void {|E128309:OnClick|}(object sender, CustomEventArgs e)
                               {
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLocalFunctionIsAsyncVoid()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncVoidEventOrLocalFunctionAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               void M()
                               {
                                   async void {|E128309:Run|}()
                                   {
                                       await Task.Yield();
                                   }

                                   Run();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMethodIsCoveredByE128007()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncVoidEventOrLocalFunctionAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               async void M()
                               {
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenStaticLocalFunctionIsAsyncVoid()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncVoidEventOrLocalFunctionAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               void M()
                               {
                                   static async void {|E128309:Run|}(int value)
                                   {
                                       await Task.Delay(value);
                                   }

                                   Run(1);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLocalFunctionHasEventHandlerSignature()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncVoidEventOrLocalFunctionAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           class C
                           {
                               void M()
                               {
                                   async void {|E128309:Handler|}(object sender, EventArgs e)
                                   {
                                       await Task.Yield();
                                   }

                                   Handler(null, EventArgs.Empty);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenStaticEventHandlerIsAsyncVoid()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncVoidEventOrLocalFunctionAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           class C
                           {
                               private static async void {|E128309:Handle|}(object sender, EventArgs e)
                               {
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTwoParameterMethodIsNotAnEventHandlerSignature()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncVoidEventOrLocalFunctionAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               async void M(object sender, int value)
                               {
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenEventHandlerReturnsTask()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncVoidEventOrLocalFunctionAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task OnClick(object sender, EventArgs e)
                               {
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenEventHandlerIsSynchronousWrapper()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncVoidEventOrLocalFunctionAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           class C
                           {
                               void OnClick(object sender, EventArgs e)
                               {
                                   _ = RunAsync();
                               }

                               async Task RunAsync()
                               {
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLocalFunctionReturnsTask()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncVoidEventOrLocalFunctionAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               void M()
                               {
                                   async Task Run()
                                   {
                                       await Task.Yield();
                                   }

                                   Run();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLocalFunctionIsSynchronousVoid()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncVoidEventOrLocalFunctionAnalyzer>("""
                           class C
                           {
                               void M()
                               {
                                   void Run() { }

                                   Run();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAsyncVoidLambdaIsUsed()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncVoidEventOrLocalFunctionAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           class C
                           {
                               void M()
                               {
                                   Action action = async () => await Task.Yield();
                                   action();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenEventHandlerIsSynchronous()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncVoidEventOrLocalFunctionAnalyzer>("""
                           using System;

                           class C
                           {
                               void OnClick(object sender, EventArgs e) { }
                           }
                           """);
    }
}
