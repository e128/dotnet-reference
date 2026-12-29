using System.Threading.Tasks;
using E128.Analyzers.Design;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class SyncOverAsyncE128AnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task TaskResult_InMethod_FiresE128008()
    {
        return AnalyzerTestRunner.VerifyAsync<SyncOverAsyncAnalyzer>("""
                           using System.Threading.Tasks;
                           class C
                           {
                               void M()
                               {
                                   var t = Task.FromResult(42);
                                   var x = {|E128008:t.Result|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task GetAwaiterGetResult_InMethod_FiresE128008()
    {
        return AnalyzerTestRunner.VerifyAsync<SyncOverAsyncAnalyzer>("""
                           using System.Threading.Tasks;
                           class C
                           {
                               void M()
                               {
                                   var t = Task.FromResult(42);
                                   var x = t.{|E128008:GetAwaiter|}().GetResult();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TaskResult_InsideNameof_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<SyncOverAsyncAnalyzer>("""
            using System.Threading.Tasks;
            class C
            {
                string M(Task<int> task) => nameof(task.Result);
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TaskResult_InStaticMain_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<SyncOverAsyncAnalyzer>("""
                           using System.Threading.Tasks;
                           class Program
                           {
                               static void Main()
                               {
                                   var t = Task.FromResult(42);
                                   var x = t.Result;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TaskResult_InDispose_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<SyncOverAsyncAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;
                           class C : IDisposable
                           {
                               public void Dispose()
                               {
                                   var t = Task.FromResult(42);
                                   var x = t.Result;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TaskResult_InAsyncMethod_FiresE128008()
    {
        return AnalyzerTestRunner.VerifyAsync<SyncOverAsyncAnalyzer>("""
                           using System.Threading.Tasks;
                           class C
                           {
                               async Task M()
                               {
                                   var t = Task.FromResult(42);
                                   var x = {|E128008:t.Result|};
                                   await Task.CompletedTask;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task GetAwaiterGetResult_InSyncOnlyInterfaceImplementation_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<SyncOverAsyncAnalyzer>("""
                           using System.Threading.Tasks;
                           interface IStartupConfig
                           {
                               void PostConfigure(string name);
                           }
                           class C : IStartupConfig
                           {
                               public void PostConfigure(string name)
                               {
                                   var t = Task.FromResult(42);
                                   _ = Task.Run(() => t).GetAwaiter().GetResult();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TaskResult_InSyncOnlyInterfaceImplementation_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<SyncOverAsyncAnalyzer>("""
                           using System.Threading.Tasks;
                           interface IStartupConfig
                           {
                               void PostConfigure(string name);
                           }
                           class C : IStartupConfig
                           {
                               public void PostConfigure(string name)
                               {
                                   var t = Task.FromResult(42);
                                   _ = t.Result;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task GetAwaiterGetResult_InSyncOnlyOverride_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<SyncOverAsyncAnalyzer>("""
                           using System.Threading.Tasks;
                           class Base
                           {
                               public virtual void Configure()
                               {
                               }
                           }
                           class C : Base
                           {
                               public override void Configure()
                               {
                                   var t = Task.FromResult(42);
                                   _ = t.GetAwaiter().GetResult();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task GetAwaiterGetResult_InInterfaceImplementationWithAsyncSibling_FiresE128008()
    {
        return AnalyzerTestRunner.VerifyAsync<SyncOverAsyncAnalyzer>("""
                           using System.Threading.Tasks;
                           interface IStartupConfig
                           {
                               void PostConfigure(string name);

                               Task PostConfigureAsync(string name);
                           }
                           class C : IStartupConfig
                           {
                               public void PostConfigure(string name)
                               {
                                   var t = Task.FromResult(42);
                                   _ = t.{|E128008:GetAwaiter|}().GetResult();
                               }

                               public Task PostConfigureAsync(string name) => Task.CompletedTask;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task GetAwaiterGetResult_InPlainMethodWithContractLikeName_FiresE128008()
    {
        return AnalyzerTestRunner.VerifyAsync<SyncOverAsyncAnalyzer>("""
                           using System.Threading.Tasks;
                           class C
                           {
                               public void PostConfigure(string name)
                               {
                                   var t = Task.FromResult(42);
                                   _ = t.{|E128008:GetAwaiter|}().GetResult();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NonTaskResult_PropertyNamedResult_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<SyncOverAsyncAnalyzer>("""
                           class MyClass
                           {
                               public int Result { get; set; }
                           }
                           class C
                           {
                               void M()
                               {
                                   var obj = new MyClass();
                                   var x = obj.Result;
                               }
                           }
                           """);
    }
}
