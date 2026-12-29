using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class TaskFromResultValueTaskAnalyzerTests
{
    private static readonly AnalyzerTestOptions EnabledOptions =
        new() { AnalyzerConfig = ("/.globalconfig", "is_global = true\ne128_prefer_valuetask_return = true") };

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenANonAsyncTaskMethodReturnsTaskFromResult()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskFromResultValueTaskAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               public Task<int> {|E128460:GetAsync|}(bool fast)
                               {
                                   if (fast)
                                   {
                                       return Task.FromResult(1);
                                   }

                                   return Task.Run(() => 1);
                               }
                           }
                           """, options: EnabledOptions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheMethodOverridesOrImplementsAnInterface()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskFromResultValueTaskAnalyzer>("""
                           using System.Threading.Tasks;

                           interface IReader
                           {
                               Task<int> ReadAsync();
                           }

                           abstract class Base
                           {
                               public abstract Task<int> LoadAsync();
                           }

                           sealed class C : Base, IReader
                           {
                               public Task<int> ReadAsync() => Task.FromResult(1);

                               public override Task<int> LoadAsync() => Task.FromResult(2);
                           }

                           sealed class D : IReader
                           {
                               Task<int> IReader.ReadAsync() => Task.FromResult(3);
                           }
                           """, options: EnabledOptions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnExpressionBodyReturnsTaskFromResult()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskFromResultValueTaskAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               public Task<int> {|E128460:GetAsync|}() => Task.FromResult(1);
                           }
                           """, options: EnabledOptions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheTaskReturnIsNonGeneric()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskFromResultValueTaskAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               public Task {|E128460:RunAsync|}()
                               {
                                   return Task.FromResult(0);
                               }
                           }
                           """, options: EnabledOptions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ByDefaultWithoutTheOption()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskFromResultValueTaskAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               public Task<int> GetAsync()
                               {
                                   return Task.FromResult(1);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheMethodIsAsync()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskFromResultValueTaskAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               public async Task<int> GetAsync()
                               {
                                   await Task.Yield();
                                   return 1;
                               }
                           }
                           """, options: EnabledOptions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheMethodReturnsValueTask()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskFromResultValueTaskAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               public ValueTask<int> GetAsync()
                               {
                                   return ValueTask.FromResult(1);
                               }
                           }
                           """, options: EnabledOptions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheFromResultCallIsInsideANestedFunction()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskFromResultValueTaskAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               public Task<int> GetAsync()
                               {
                                   Task<int> Local() => Task.FromResult(1);
                                   return Local();
                               }
                           }
                           """, options: EnabledOptions);
    }
}
