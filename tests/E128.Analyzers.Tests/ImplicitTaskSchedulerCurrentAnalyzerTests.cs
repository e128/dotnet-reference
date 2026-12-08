using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ImplicitTaskSchedulerCurrentAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenContinueWithOmitsTaskScheduler()
    {
        return AnalyzerTestRunner.VerifyAsync<ImplicitTaskSchedulerCurrentAnalyzer>("""
                           using System.Threading.Tasks;

                           class Test
                           {
                               void F()
                               {
                                   Task t = null;
                                   t.{|E128314:ContinueWith|}(_ => { });
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenGenericContinueWithOmitsTaskScheduler()
    {
        return AnalyzerTestRunner.VerifyAsync<ImplicitTaskSchedulerCurrentAnalyzer>("""
                           using System.Threading;
                           using System.Threading.Tasks;

                           class Test
                           {
                               void F()
                               {
                                   Task<int> t = null;
                                   t.{|E128314:ContinueWith|}(_ => 1);
                                   t.{|E128314:ContinueWith|}(_ => 1, CancellationToken.None);
                                   t.{|E128314:ContinueWith|}(_ => 1, TaskContinuationOptions.None);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTaskFactoryStartNewOmitsTaskScheduler()
    {
        return AnalyzerTestRunner.VerifyAsync<ImplicitTaskSchedulerCurrentAnalyzer>("""
                           using System.Threading.Tasks;

                           class Test
                           {
                               void F()
                               {
                                   Task.Factory.{|E128314:StartNew|}(() => { });
                                   Task<int>.Factory.{|E128314:StartNew|}(() => 1);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenStartNewPassesCancellationTokenAndOptionsOnly()
    {
        return AnalyzerTestRunner.VerifyAsync<ImplicitTaskSchedulerCurrentAnalyzer>("""
                           using System.Threading;
                           using System.Threading.Tasks;

                           class Test
                           {
                               void F()
                               {
                                   Task.Factory.{|E128314:StartNew|}(() => { }, TaskCreationOptions.LongRunning);
                                   Task.Factory.{|E128314:StartNew|}(() => { }, CancellationToken.None);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenStartNewRunsOnPrivateTaskFactory()
    {
        return AnalyzerTestRunner.VerifyAsync<ImplicitTaskSchedulerCurrentAnalyzer>("""
                           using System.Threading.Tasks;

                           class Test
                           {
                               TaskFactory factory;

                               void F()
                               {
                                   factory.StartNew(() => { });
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenContinueWithPassesTaskScheduler()
    {
        return AnalyzerTestRunner.VerifyAsync<ImplicitTaskSchedulerCurrentAnalyzer>("""
                           using System.Threading;
                           using System.Threading.Tasks;

                           class Test
                           {
                               void F()
                               {
                                   Task t = null;
                                   t.ContinueWith(_ => { }, TaskScheduler.Default);
                                   t.ContinueWith(_ => { }, TaskScheduler.Current);
                                   t.ContinueWith(_ => { }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenStartNewPassesTaskScheduler()
    {
        return AnalyzerTestRunner.VerifyAsync<ImplicitTaskSchedulerCurrentAnalyzer>("""
                           using System.Threading;
                           using System.Threading.Tasks;

                           class Test
                           {
                               void F()
                               {
                                   Task.Factory.StartNew(() => { }, CancellationToken.None, TaskCreationOptions.None, TaskScheduler.Default);
                                   Task.Factory.StartNew(() => { }, CancellationToken.None, TaskCreationOptions.None, TaskScheduler.Current);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMethodsBelongToUserTypes()
    {
        return AnalyzerTestRunner.VerifyAsync<ImplicitTaskSchedulerCurrentAnalyzer>("""
                           using System;

                           class Other
                           {
                               public void ContinueWith(Action<object> action) { }

                               public void StartNew(Action action) { }
                           }

                           class Test
                           {
                               void F(Other other)
                               {
                                   other.ContinueWith(_ => { });
                                   other.StartNew(() => { });
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTaskRunIsUsed()
    {
        return AnalyzerTestRunner.VerifyAsync<ImplicitTaskSchedulerCurrentAnalyzer>("""
                           using System.Threading.Tasks;

                           class Test
                           {
                               void F()
                               {
                                   Task.Run(() => { });
                               }
                           }
                           """);
    }
}
