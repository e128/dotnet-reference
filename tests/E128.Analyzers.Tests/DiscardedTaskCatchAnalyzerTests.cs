using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DiscardedTaskCatchAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<DiscardedTaskCatchAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenCalleeCatchesTypedException()
    {
        return VerifyAsync("""
                           using System;
                           using System.IO;
                           using System.Threading.Tasks;

                           class Test
                           {
                               async Task RefreshAsync()
                               {
                                   _ = {|E128483:LoadAsync()|};
                                   await Task.CompletedTask;
                               }

                               async Task LoadAsync()
                               {
                                   try
                                   {
                                       await Task.Delay(1);
                                   }
                                   catch (IOException)
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenCalleeCatchesExceptionWithFilter()
    {
        return VerifyAsync("""
                           using System;
                           using System.IO;
                           using System.Threading.Tasks;

                           class Test
                           {
                               void Refresh()
                               {
                                   _ = {|E128483:LoadAsync()|};
                               }

                               async Task LoadAsync()
                               {
                                   try
                                   {
                                       await Task.Delay(1);
                                   }
                                   catch (Exception ex) when (ex is IOException)
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenCalleeHasSeveralSpecificCatches()
    {
        return VerifyAsync("""
                           using System;
                           using System.IO;
                           using System.Threading.Tasks;

                           class Test
                           {
                               void Refresh()
                               {
                                   _ = {|E128483:LoadAsync()|};
                               }

                               async Task LoadAsync()
                               {
                                   try
                                   {
                                       await Task.Delay(1);
                                   }
                                   catch (IOException)
                                   {
                                   }
                                   catch (InvalidOperationException)
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenDiscardInvocationIsParenthesized()
    {
        return VerifyAsync("""
                           using System.IO;
                           using System.Threading.Tasks;

                           class Test
                           {
                               void Refresh()
                               {
                                   _ = ({|E128483:LoadAsync()|});
                               }

                               async Task LoadAsync()
                               {
                                   try
                                   {
                                       await Task.Delay(1);
                                   }
                                   catch (IOException)
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTaskIsGenericOrValueTask()
    {
        return VerifyAsync("""
                           using System;
                           using System.IO;
                           using System.Threading.Tasks;

                           class Test
                           {
                               void Refresh()
                               {
                                   _ = {|E128483:LoadCountAsync()|};
                                   _ = {|E128483:LoadValueAsync()|};
                               }

                               async Task<int> LoadCountAsync()
                               {
                                   try
                                   {
                                       await Task.Delay(1);
                                   }
                                   catch (IOException)
                                   {
                                   }

                                   return 0;
                               }

                               async ValueTask LoadValueAsync()
                               {
                                   try
                                   {
                                       await Task.Delay(1);
                                   }
                                   catch (InvalidOperationException)
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenForwardingMethodReturnsFilteredCallee()
    {
        return VerifyAsync("""
                           using System.IO;
                           using System.Threading.Tasks;

                           class Test
                           {
                               void Refresh()
                               {
                                   _ = {|E128483:ExpressionForwardAsync()|};
                                   _ = {|E128483:BlockForwardAsync()|};
                                   _ = {|E128483:ChainFirstAsync()|};
                               }

                               Task ExpressionForwardAsync() => LoadAsync();

                               Task BlockForwardAsync()
                               {
                                   return LoadAsync();
                               }

                               Task ChainFirstAsync() => ChainSecondAsync();

                               Task ChainSecondAsync() => LoadAsync();

                               async Task LoadAsync()
                               {
                                   try
                                   {
                                       await Task.Delay(1);
                                   }
                                   catch (IOException)
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCalleeHasBareCatch()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class Test
                           {
                               void Refresh()
                               {
                                   _ = LoadAsync();
                               }

                               async Task LoadAsync()
                               {
                                   try
                                   {
                                       await Task.Delay(1);
                                   }
                                   catch
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCalleeHasUnfilteredExceptionCatch()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           class Test
                           {
                               void Refresh()
                               {
                                   _ = LoadAsync();
                               }

                               async Task LoadAsync()
                               {
                                   try
                                   {
                                       await Task.Delay(1);
                                   }
                                   catch (Exception)
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCalleeHasCatchAllAmongSpecificCatches()
    {
        return VerifyAsync("""
                           using System;
                           using System.IO;
                           using System.Threading.Tasks;

                           class Test
                           {
                               void Refresh()
                               {
                                   _ = LoadAsync();
                               }

                               async Task LoadAsync()
                               {
                                   try
                                   {
                                       await Task.Delay(1);
                                   }
                                   catch (IOException)
                                   {
                                   }
                                   catch (Exception)
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCalleeHasNoCatchClause()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class Test
                           {
                               void Refresh()
                               {
                                   _ = LoadAsync();
                               }

                               Task LoadAsync() => Task.CompletedTask;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenForwardedChainHasNoCatchOrCatchAll()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           class Test
                           {
                               void Refresh()
                               {
                                   _ = NoCatchAsync();
                                   _ = CatchesAllAsync();
                                   Task other = NoCatchAsync();
                                   _ = other;
                               }

                               Task NoCatchAsync() => LoadAsync();

                               Task CatchesAllAsync() => SafeAsync();

                               Task LoadAsync() => Task.CompletedTask;

                               async Task SafeAsync()
                               {
                                   try
                                   {
                                       await Task.Delay(1);
                                   }
                                   catch (Exception)
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCalleeIsMetadataOrInterface()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           interface ILoader
                           {
                               Task LoadAsync();
                           }

                           class Test
                           {
                               void Refresh(ILoader loader)
                               {
                                   _ = Task.Delay(1);
                                   _ = loader.LoadAsync();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenUnderscoreIsALocalVariable()
    {
        return VerifyAsync("""
                           using System.IO;
                           using System.Threading.Tasks;

                           class Test
                           {
                               void Refresh()
                               {
                                   Task _ = Task.CompletedTask;
                                   _ = LoadAsync();
                               }

                               async Task LoadAsync()
                               {
                                   try
                                   {
                                       await Task.Delay(1);
                                   }
                                   catch (IOException)
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenResultIsAwaitedOrNotATask()
    {
        return VerifyAsync("""
                           using System.IO;
                           using System.Threading.Tasks;

                           class Test
                           {
                               async Task RefreshAsync()
                               {
                                   _ = await LoadCountAsync();
                                   _ = Count();
                               }

                               int Count() => 1;

                               async Task<int> LoadCountAsync()
                               {
                                   try
                                   {
                                       await Task.Delay(1);
                                   }
                                   catch (IOException)
                                   {
                                   }

                                   return 0;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCalleeCatchSitsInsideLambda()
    {
        return VerifyAsync("""
                           using System;
                           using System.IO;
                           using System.Threading.Tasks;

                           class Test
                           {
                               void Refresh()
                               {
                                   _ = LoadAsync();
                               }

                               Task LoadAsync()
                               {
                                   Action callback = () =>
                                   {
                                       try
                                       {
                                       }
                                       catch (IOException)
                                       {
                                       }
                                   };
                                   return Task.CompletedTask;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenForwardingCycleHasNoCatch()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class Test
                           {
                               void Refresh()
                               {
                                   _ = FirstAsync();
                               }

                               Task FirstAsync() => SecondAsync();

                               Task SecondAsync() => FirstAsync();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCallCannotBind()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class Test
                           {
                               void Refresh()
                               {
                                   _ = {|CS0103:MissingAsync|}();
                                   Task other = null;
                                   _ = other;
                               }
                           }
                           """);
    }
}
