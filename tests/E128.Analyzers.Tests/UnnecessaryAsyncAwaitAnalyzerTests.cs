using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class UnnecessaryAsyncAwaitAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenBlockBodyReturnsTheAwaitedTask()
    {
        return AnalyzerTestRunner.VerifyAsync<UnnecessaryAsyncAwaitAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               private static Task<int> GetAsync() => Task.FromResult(1);

                               public async Task<int> RunAsync()
                               {
                                   return {|E128362:await GetAsync()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenExpressionBodyAwaitsTheTask()
    {
        return AnalyzerTestRunner.VerifyAsync<UnnecessaryAsyncAwaitAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               private static Task<int> GetAsync() => Task.FromResult(1);

                               public async Task<int> RunAsync() => {|E128362:await GetAsync()|};
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenNonGenericTaskIsAwaitedAsTheLastStatement()
    {
        return AnalyzerTestRunner.VerifyAsync<UnnecessaryAsyncAwaitAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               public async Task RunAsync()
                               {
                                   {|E128362:await Task.Delay(1)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenValueTaskIsAwaitReturned()
    {
        return AnalyzerTestRunner.VerifyAsync<UnnecessaryAsyncAwaitAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               public async ValueTask<int> ValueAsync() => {|E128362:await new ValueTask<int>(1)|};
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenConfigureAwaitWrapsTheAwaitedTask()
    {
        return AnalyzerTestRunner.VerifyAsync<UnnecessaryAsyncAwaitAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               public async Task RunAsync()
                               {
                                   {|E128362:await Task.Delay(1).ConfigureAwait(false)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAStatementFollowsTheAwait()
    {
        return AnalyzerTestRunner.VerifyAsync<UnnecessaryAsyncAwaitAnalyzer>("""
                           using System.IO;
                           using System.Threading.Tasks;

                           class C
                           {
                               public async Task RunAsync()
                               {
                                   await File.WriteAllTextAsync("page.md", "content");

                                   Assert();
                               }

                               private void Assert()
                               {
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheMethodHasAnotherAwait()
    {
        return AnalyzerTestRunner.VerifyAsync<UnnecessaryAsyncAwaitAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               public async Task<int> SumAsync()
                               {
                                   var first = await Task.FromResult(1);
                                   return await Task.FromResult(first + 1);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAStatementPrecedesTheAwait()
    {
        return AnalyzerTestRunner.VerifyAsync<UnnecessaryAsyncAwaitAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               public async Task<int> RunAsync()
                               {
                                   var value = 1;
                                   return await Task.FromResult(value);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheAwaitSitsInsideTryCatch()
    {
        return AnalyzerTestRunner.VerifyAsync<UnnecessaryAsyncAwaitAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           class C
                           {
                               public async Task<int> RunAsync()
                               {
                                   try
                                   {
                                       return await Task.FromResult(1);
                                   }
                                   catch (InvalidOperationException)
                                   {
                                       return 0;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheAwaitedTypeDiffersFromTheReturnType()
    {
        return AnalyzerTestRunner.VerifyAsync<UnnecessaryAsyncAwaitAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               public async Task<object> RunAsync() => await Task.FromResult("text");
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheTaskIsReturnedDirectly()
    {
        return AnalyzerTestRunner.VerifyAsync<UnnecessaryAsyncAwaitAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               public Task<int> RunAsync() => Task.FromResult(1);
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAsyncLambdaAndLocalFunctionPassTasksThrough()
    {
        return AnalyzerTestRunner.VerifyAsync<UnnecessaryAsyncAwaitAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           class C
                           {
                               public Func<Task<int>> Make() => async () => await Task.FromResult(1);

                               public Task<int> Run()
                               {
                                   async Task<int> Local() => await Task.FromResult(2);

                                   return Local();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheMethodHasAnotherReturn()
    {
        return AnalyzerTestRunner.VerifyAsync<UnnecessaryAsyncAwaitAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               public async Task<int> ValueAsync(bool cached)
                               {
                                   if (cached)
                                   {
                                       return 0;
                                   }

                                   return await Task.FromResult(1);
                               }
                           }
                           """);
    }
}
