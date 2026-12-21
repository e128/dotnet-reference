using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class UnfilteredCancellationLoopExitAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_BreakInWhileLoop()
    {
        return AnalyzerTestRunner.VerifyAsync<UnfilteredCancellationLoopExitAnalyzer>("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;
                           class C
                           {
                               async Task M(CancellationToken token)
                               {
                                   while (true)
                                   {
                                       try
                                       {
                                           await Task.Delay(10, token);
                                       }
                                       {|E128368:catch|} (OperationCanceledException)
                                       {
                                           break;
                                       }
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ReturnForDerivedTypeInForeach()
    {
        return AnalyzerTestRunner.VerifyAsync<UnfilteredCancellationLoopExitAnalyzer>("""
                           using System.Collections.Generic;
                           using System.Threading;
                           using System.Threading.Tasks;
                           class C
                           {
                               async Task<int> M(IEnumerable<int> items, CancellationToken token)
                               {
                                   foreach (var item in items)
                                   {
                                       try
                                       {
                                           await Task.Delay(item, token);
                                       }
                                       {|E128368:catch|} (TaskCanceledException)
                                       {
                                           return -1;
                                       }
                                   }

                                   return 0;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_OncePerCatchWithTwoExits()
    {
        return AnalyzerTestRunner.VerifyAsync<UnfilteredCancellationLoopExitAnalyzer>("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;
                           class C
                           {
                               async Task M(CancellationToken token)
                               {
                                   for (var i = 0; i < 3; i++)
                                   {
                                       try
                                       {
                                           await Task.Delay(10, token);
                                       }
                                       {|E128368:catch|} (OperationCanceledException)
                                       {
                                           if (i > 1)
                                           {
                                               break;
                                           }

                                           continue;
                                       }
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenFilterPresent()
    {
        return AnalyzerTestRunner.VerifyAsync<UnfilteredCancellationLoopExitAnalyzer>("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;
                           class C
                           {
                               async Task M(CancellationToken token)
                               {
                                   while (true)
                                   {
                                       try
                                       {
                                           await Task.Delay(10, token);
                                       }
                                       catch (OperationCanceledException) when (token.IsCancellationRequested)
                                       {
                                           break;
                                       }
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenCatchRethrows()
    {
        return AnalyzerTestRunner.VerifyAsync<UnfilteredCancellationLoopExitAnalyzer>("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;
                           class C
                           {
                               async Task M(CancellationToken token)
                               {
                                   while (true)
                                   {
                                       try
                                       {
                                           await Task.Delay(10, token);
                                       }
                                       catch (OperationCanceledException)
                                       {
                                           if (token.IsCancellationRequested)
                                           {
                                               throw;
                                           }

                                           break;
                                       }
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_CatchOutsideLoopWithoutTokenParameter()
    {
        return AnalyzerTestRunner.VerifyAsync<UnfilteredCancellationLoopExitAnalyzer>("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;
                           class C
                           {
                               async Task<int> M()
                               {
                                   try
                                   {
                                       await Task.Delay(10);
                                   }
                                   catch (OperationCanceledException)
                                   {
                                       return -1;
                                   }

                                   return 0;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_CatchOutsideLoopReturnsFallbackInTokenMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<UnfilteredCancellationLoopExitAnalyzer>("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;
                           class C
                           {
                               async Task<int> M(CancellationToken token)
                               {
                                   try
                                   {
                                       await Task.Delay(10, token);
                                   }
                                   {|E128368:catch|} (OperationCanceledException)
                                   {
                                       return -1;
                                   }

                                   return 0;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_CatchOutsideLoopSwallowsCancellationInTokenMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<UnfilteredCancellationLoopExitAnalyzer>("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;
                           class C
                           {
                               async Task M(CancellationToken token)
                               {
                                   try
                                   {
                                       await Task.Delay(10, token);
                                   }
                                   {|E128368:catch|} (OperationCanceledException)
                                   {
                                       await Task.Delay(10);
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_CatchOutsideLoopWhenCatchCallsThrowIfCancellationRequested()
    {
        return AnalyzerTestRunner.VerifyAsync<UnfilteredCancellationLoopExitAnalyzer>("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;
                           class C
                           {
                               async Task<int> M(CancellationToken token)
                               {
                                   try
                                   {
                                       await Task.Delay(10, token);
                                   }
                                   catch (OperationCanceledException)
                                   {
                                       token.ThrowIfCancellationRequested();
                                       return -1;
                                   }

                                   return 0;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_CatchOutsideLoopWhenCatchRethrowsOnCallerToken()
    {
        return AnalyzerTestRunner.VerifyAsync<UnfilteredCancellationLoopExitAnalyzer>("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;
                           class C
                           {
                               async Task<int> M(CancellationToken token)
                               {
                                   try
                                   {
                                       await Task.Delay(10, token);
                                   }
                                   catch (OperationCanceledException)
                                   {
                                       if (token.IsCancellationRequested)
                                       {
                                           throw;
                                       }

                                       return -1;
                                   }

                                   return 0;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_CatchOutsideLoopWhenCatchLambdaThrows()
    {
        return AnalyzerTestRunner.VerifyAsync<UnfilteredCancellationLoopExitAnalyzer>("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;
                           class C
                           {
                               async Task<Func<int>> M(CancellationToken token)
                               {
                                   try
                                   {
                                       await Task.Delay(10, token);
                                   }
                                   {|E128368:catch|} (OperationCanceledException)
                                   {
                                       return () => throw new InvalidOperationException();
                                   }

                                   return () => 0;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_CatchOutsideLoopWhenEarlierFilteredCatchRethrows()
    {
        return AnalyzerTestRunner.VerifyAsync<UnfilteredCancellationLoopExitAnalyzer>("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;
                           class C
                           {
                               async Task<int> M(CancellationToken token)
                               {
                                   try
                                   {
                                       await Task.Delay(10, token);
                                   }
                                   catch (OperationCanceledException) when (token.IsCancellationRequested)
                                   {
                                       throw;
                                   }
                                   catch (OperationCanceledException)
                                   {
                                       return -1;
                                   }

                                   return 0;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_CatchOutsideLoopWhenEarlierFilterIsNegated()
    {
        return AnalyzerTestRunner.VerifyAsync<UnfilteredCancellationLoopExitAnalyzer>("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;
                           class C
                           {
                               async Task<int> M(CancellationToken token)
                               {
                                   try
                                   {
                                       await Task.Delay(10, token);
                                   }
                                   catch (OperationCanceledException) when (!token.IsCancellationRequested)
                                   {
                                       return -1;
                                   }
                                   {|E128368:catch|} (OperationCanceledException)
                                   {
                                       return -2;
                                   }

                                   return 0;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_CatchOutsideLoopWhenCatchIsFiltered()
    {
        return AnalyzerTestRunner.VerifyAsync<UnfilteredCancellationLoopExitAnalyzer>("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;
                           class C
                           {
                               async Task<int> M(CancellationToken token)
                               {
                                   try
                                   {
                                       await Task.Delay(10, token);
                                   }
                                   catch (OperationCanceledException) when (token.IsCancellationRequested)
                                   {
                                       return -1;
                                   }

                                   return 0;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_CatchOutsideLoopInLocalFunctionWithTokenParameter()
    {
        return AnalyzerTestRunner.VerifyAsync<UnfilteredCancellationLoopExitAnalyzer>("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;
                           class C
                           {
                               async Task<int> M(CancellationToken token)
                               {
                                   return await LocalAsync(token);

                                   static async Task<int> LocalAsync(CancellationToken localToken)
                                   {
                                       try
                                       {
                                           await Task.Delay(10, localToken);
                                       }
                                       {|E128368:catch|} (OperationCanceledException)
                                       {
                                           return -1;
                                       }

                                       return 0;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_OtherExceptionType()
    {
        return AnalyzerTestRunner.VerifyAsync<UnfilteredCancellationLoopExitAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;
                           class C
                           {
                               async Task M()
                               {
                                   while (true)
                                   {
                                       try
                                       {
                                           await Task.Delay(10);
                                       }
                                       catch (InvalidOperationException)
                                       {
                                           break;
                                       }
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_BreakBelongsToNestedLoop()
    {
        return AnalyzerTestRunner.VerifyAsync<UnfilteredCancellationLoopExitAnalyzer>("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;
                           class C
                           {
                               async Task M(CancellationToken token)
                               {
                                   while (true)
                                   {
                                       try
                                       {
                                           await Task.Delay(10, token);
                                       }
                                       catch (OperationCanceledException)
                                       {
                                           foreach (var i in new[] { 1, 2 })
                                           {
                                               break;
                                           }
                                       }
                                   }
                               }
                           }
                           """);
    }
}
