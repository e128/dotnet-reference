using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class TaskResultDiscardedByDelegateAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheExpressionBodyReturnsAGenericTask()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskResultDiscardedByDelegateAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           class C
                           {
                               static Task<int> GetAsync() => Task.FromResult(1);

                               void M()
                               {
                                   Func<Task> fn = () => {|E128280:GetAsync()|};
                                   _ = fn;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheBlockBodyReturnsAGenericTask()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskResultDiscardedByDelegateAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           class C
                           {
                               static Task<int> GetAsync() => Task.FromResult(1);

                               void M()
                               {
                                   Func<Task> fn = () => { return {|E128280:GetAsync()|}; };
                                   _ = fn;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheDelegateReturnsAGenericTask()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskResultDiscardedByDelegateAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           class C
                           {
                               static Task<int> GetAsync() => Task.FromResult(1);

                               void M()
                               {
                                   Func<Task<int>> fn = () => GetAsync();
                                   _ = fn;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBodyReturnsANonGenericTask()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskResultDiscardedByDelegateAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           class C
                           {
                               static Task WorkAsync() => Task.CompletedTask;

                               void M()
                               {
                                   Func<Task> fn = () => WorkAsync();
                                   _ = fn;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLambdaIsAsync()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskResultDiscardedByDelegateAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           class C
                           {
                               static Task<int> GetAsync() => Task.FromResult(1);

                               void M()
                               {
                                   Func<Task> fn = async () => { _ = await GetAsync(); };
                                   _ = fn;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheDelegateIsAMethodGroup()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskResultDiscardedByDelegateAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           class C
                           {
                               static Task<int> GetAsync() => Task.FromResult(1);

                               void M()
                               {
                                   Func<Task> fn = GetAsync;
                                   _ = fn;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLambdaIsAnAssertThrowsAsyncArgument()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskResultDiscardedByDelegateAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           namespace Xunit
                           {
                               public static class Assert
                               {
                                   public static Task<T> ThrowsAsync<T>(Func<Task> testCode) where T : Exception => null!;
                               }
                           }

                           class C
                           {
                               static Task<int> GetAsync() => Task.FromResult(1);

                               static Task M() => Xunit.Assert.ThrowsAsync<InvalidOperationException>(() => GetAsync());
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAUserHelperTakesTheLambda()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskResultDiscardedByDelegateAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           class C
                           {
                               static Task<int> GetAsync() => Task.FromResult(1);

                               static void ThrowsAsync(Func<Task> testCode) { }

                               void M()
                               {
                                   ThrowsAsync(() => {|E128280:GetAsync()|});
                               }
                           }
                           """);
    }
}
