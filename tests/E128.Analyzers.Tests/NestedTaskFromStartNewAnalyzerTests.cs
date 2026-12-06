using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class NestedTaskFromStartNewAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheNestedTaskIsAwaitedOnce()
    {
        return AnalyzerTestRunner.VerifyAsync<NestedTaskFromStartNewAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M()
                               {
                                   await {|E128279:Task.Factory.StartNew(() => Task.Delay(1000))|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheNestedTaskIsConvertedToTask()
    {
        return AnalyzerTestRunner.VerifyAsync<NestedTaskFromStartNewAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               Task M()
                               {
                                   return {|E128279:Task.Factory.StartNew(() => Task.Delay(1000))|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheLambdaIsAsync()
    {
        return AnalyzerTestRunner.VerifyAsync<NestedTaskFromStartNewAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M()
                               {
                                   await {|E128279:Task.Factory.StartNew(async () => await Task.Delay(1000))|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheNestedTaskIsUnwrapped()
    {
        return AnalyzerTestRunner.VerifyAsync<NestedTaskFromStartNewAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M()
                               {
                                   await Task.Factory.StartNew(() => Task.Delay(1000)).Unwrap();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLambdaIsSynchronous()
    {
        return AnalyzerTestRunner.VerifyAsync<NestedTaskFromStartNewAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M()
                               {
                                   await Task.Factory.StartNew(() => Console.WriteLine("work"));
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheNestedTaskIsAwaitedTwice()
    {
        return AnalyzerTestRunner.VerifyAsync<NestedTaskFromStartNewAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M()
                               {
                                   await (await Task.Factory.StartNew(() => Task.Delay(1000)));
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheTaskIsStoredAndUnwrappedLater()
    {
        return AnalyzerTestRunner.VerifyAsync<NestedTaskFromStartNewAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M()
                               {
                                   Task<Task> nested = Task.Factory.StartNew(() => Task.Delay(1000));
                                   await nested.Unwrap();
                               }
                           }
                           """);
    }
}
