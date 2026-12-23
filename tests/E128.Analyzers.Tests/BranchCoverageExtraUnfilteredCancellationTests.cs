using System;
using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BranchCoverageExtraUnfilteredCancellationTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<UnfilteredCancellationLoopExitAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_Throws_WhenContextIsNull()
    {
        var analyzer = new UnfilteredCancellationLoopExitAnalyzer();

        _ = Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_InTopLevelStatements()
    {
        return AnalyzerTestRunner.VerifyAsync<UnfilteredCancellationLoopExitAnalyzer>(
            """
            using System;
            using System;
            using System.Threading;
            using System.Threading.Tasks;

            var token = CancellationToken.None;
            try
            {
                _ = Task.Delay(10, token);
            }
            catch (OperationCanceledException)
            {
                _ = token;
            }
            """,
            options: new AnalyzerTestOptions { OutputKind = OutputKind.ConsoleApplication });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_InPropertyAccessor()
    {
        return VerifyAsync("""
                           using System;

                           class C
                           {
                               int Value
                               {
                                   get
                                   {
                                       try
                                       {
                                           return 0;
                                       }
                                       catch (OperationCanceledException)
                                       {
                                           return -1;
                                       }
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenCatchCallsThrowIfCancellationRequestedOnALocalCopy()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(CancellationToken token)
                               {
                                   var local = token;
                                   try
                                   {
                                       await Task.Delay(10, token);
                                   }
                                   {|E128368:catch|} (OperationCanceledException)
                                   {
                                       local.ThrowIfCancellationRequested();
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenCatchCallsThrowIfCancellationRequestedOnALambdaParameter()
    {
        return VerifyAsync("""
                           using System;
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(CancellationToken token)
                               {
                                   Func<CancellationToken, Task> work = async other =>
                                   {
                                       try
                                       {
                                           await Task.Delay(10, other);
                                       }
                                       {|E128368:catch|} (OperationCanceledException)
                                       {
                                           other.ThrowIfCancellationRequested();
                                       }
                                   };

                                   await work(token);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenEarlierCatchHasNoFilter()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;

                           class C
                           {
                               int M(CancellationToken token)
                               {
                                   try
                                   {
                                   }
                                   {|E128368:catch|} (TaskCanceledException)
                                   {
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
    public Task Reports_WhenEarlierFilterChecksANonCancellationTokenProperty()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;

                           class C
                           {
                               int M(CancellationToken token)
                               {
                                   try
                                   {
                                   }
                                   catch (TaskCanceledException) when (token.CanBeCanceled)
                                   {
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
    public Task Reports_WhenEarlierFilterChecksAHeldCancellationProperty()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;

                           sealed class Holder
                           {
                               public bool IsCancellationRequested { get; set; }
                           }

                           class C
                           {
                               int M(CancellationToken token, Holder holder)
                               {
                                   try
                                   {
                                   }
                                   catch (TaskCanceledException) when (holder.IsCancellationRequested)
                                   {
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
    public Task Reports_WhenEarlierFilterChecksAHeldCancellationField()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;

                           sealed class Holder
                           {
                               public bool IsCancellationRequested;
                           }

                           class C
                           {
                               int M(CancellationToken token, Holder holder)
                               {
                                   try
                                   {
                                   }
                                   catch (TaskCanceledException) when (holder.IsCancellationRequested)
                                   {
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
    public Task Reports_WhenEarlierFilterGetsTheTokenFromAMethod()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;

                           class C
                           {
                               static CancellationToken GetToken() => default;

                               int M(CancellationToken token)
                               {
                                   try
                                   {
                                   }
                                   catch (TaskCanceledException) when (GetToken().IsCancellationRequested)
                                   {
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
    public Task Reports_WhenEarlierFilterNegatesAParenthesizedTokenCheck()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;

                           class C
                           {
                               int M(CancellationToken token)
                               {
                                   try
                                   {
                                   }
                                   catch (TaskCanceledException) when (!(token.IsCancellationRequested))
                                   {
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
    public Task Reports_WhenEarlierFilterChecksAnUnrelatedException()
    {
        return VerifyAsync("""
                           using System;
                           using System;
                           using System.Threading;
                           using System.Threading.Tasks;

                           class C
                           {
                               int M(CancellationToken token)
                               {
                                   try
                                   {
                                   }
                                   catch (InvalidOperationException) when (token.IsCancellationRequested)
                                   {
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
}
