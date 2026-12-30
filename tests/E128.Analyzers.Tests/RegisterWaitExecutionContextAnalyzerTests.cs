using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class RegisterWaitExecutionContextAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task RegisterWaitForSingleObjectInMethod_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<RegisterWaitExecutionContextAnalyzer>("""
            using System.Threading;
            class C
            {
                void M(WaitHandle handle)
                {
                    {|E128470:ThreadPool.RegisterWaitForSingleObject(handle, (state, timedOut) => { }, null, 1000, true)|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RegisterWaitInConstructorWithTimeSpan_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<RegisterWaitExecutionContextAnalyzer>("""
            using System;
            using System.Threading;
            class C
            {
                private readonly WaitHandle _handle = new ManualResetEvent(false);
                private readonly RegisteredWaitHandle _registration;

                C()
                {
                    _registration = {|E128470:ThreadPool.RegisterWaitForSingleObject(_handle, Callback, null, TimeSpan.FromSeconds(1), true)|};
                }

                private static void Callback(object state, bool timedOut)
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UnsafeRegisterWait_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<RegisterWaitExecutionContextAnalyzer>("""
            using System.Threading;
            class C
            {
                void M(WaitHandle handle)
                {
                    ThreadPool.UnsafeRegisterWaitForSingleObject(handle, (state, timedOut) => { }, null, 1000, true);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StaticFieldInitializer_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<RegisterWaitExecutionContextAnalyzer>("""
            using System.Threading;
            class C
            {
                private static readonly WaitHandle Handle = new ManualResetEvent(false);

                private static readonly RegisteredWaitHandle Registration =
                    ThreadPool.RegisterWaitForSingleObject(Handle, (state, timedOut) => { }, null, 1000, true);
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CustomThreadPool_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<RegisterWaitExecutionContextAnalyzer>("""
            class ThreadPool
            {
                public static void RegisterWaitForSingleObject(int value)
                {
                }
            }

            class C
            {
                void M()
                {
                    ThreadPool.RegisterWaitForSingleObject(1);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task OtherThreadPoolMethod_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<RegisterWaitExecutionContextAnalyzer>("""
            using System.Threading;
            class C
            {
                void M()
                {
                    ThreadPool.QueueUserWorkItem(state => { });
                }
            }
            """);
    }
}
