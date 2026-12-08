using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

/// <summary>
///     E128301 parity fixtures. Each reported shape mirrors a public VSTHRD001 case. The test
///     compilations declare the Visual Studio and WPF types as source stubs, because the test
///     project references neither assembly.
/// </summary>
public sealed class LegacyThreadSwitchingAnalyzerTests
{
    private const string Stubs = LegacyApiStubs + FactoryStub;

    private const string FactoryStub = """

        namespace Microsoft.VisualStudio.Threading
        {
            public class JoinableTaskFactory { }
        }
        """;

    private const string LegacyApiStubs = """

        namespace Microsoft.VisualStudio.Shell
        {
            public class ThreadHelper
            {
                public static ThreadHelper Generic => null;
                public void Invoke(System.Action action) { }
                public void BeginInvoke(System.Action action) { }
                public System.Threading.Tasks.Task InvokeAsync(System.Action action) => null;
                public void ThrowIfNotOnUIThread() { }
            }
        }

        namespace System.Windows.Threading
        {
            public enum DispatcherPriority { Normal, ContextIdle }

            public class DispatcherOperation { }

            public class Dispatcher
            {
                public static Dispatcher CurrentDispatcher => null;
                public void Invoke(System.Action action, DispatcherPriority priority) { }
                public DispatcherOperation BeginInvoke(System.Delegate method, params object[] args) => null;
                public DispatcherOperation InvokeAsync(System.Action action, DispatcherPriority priority) => null;
                public bool CheckAccess() => true;
            }
        }
        """;

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThreadHelperGenericInvokes()
    {
        return AnalyzerTestRunner.VerifyAsync<LegacyThreadSwitchingAnalyzer>("""
            using Microsoft.VisualStudio.Shell;

            class Test
            {
                void Foo()
                {
                    ThreadHelper.Generic.{|E128301:Invoke|}(delegate { });
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThreadHelperGenericBeginInvokes()
    {
        return AnalyzerTestRunner.VerifyAsync<LegacyThreadSwitchingAnalyzer>("""
            using Microsoft.VisualStudio.Shell;

            class Test
            {
                void Foo()
                {
                    ThreadHelper.Generic.{|E128301:BeginInvoke|}(delegate { });
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThreadHelperGenericInvokesAsync()
    {
        return AnalyzerTestRunner.VerifyAsync<LegacyThreadSwitchingAnalyzer>("""
            using Microsoft.VisualStudio.Shell;

            class Test
            {
                void Foo()
                {
                    ThreadHelper.Generic.{|E128301:InvokeAsync|}(delegate { });
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenDispatcherInvokes()
    {
        return AnalyzerTestRunner.VerifyAsync<LegacyThreadSwitchingAnalyzer>("""
            using System.Windows.Threading;

            class Test
            {
                void Foo()
                {
                    Dispatcher.CurrentDispatcher.{|E128301:Invoke|}(delegate { }, DispatcherPriority.ContextIdle);
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenDispatcherBeginInvokes()
    {
        return AnalyzerTestRunner.VerifyAsync<LegacyThreadSwitchingAnalyzer>("""
            using System;
            using System.Windows.Threading;

            class Test
            {
                void Foo()
                {
                    Dispatcher.CurrentDispatcher.{|E128301:BeginInvoke|}(new Action(() => { }));
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenDispatcherInvokesAsync()
    {
        return AnalyzerTestRunner.VerifyAsync<LegacyThreadSwitchingAnalyzer>("""
            using System.Windows.Threading;

            class Test
            {
                void Foo()
                {
                    Dispatcher.CurrentDispatcher.{|E128301:InvokeAsync|}(delegate { }, DispatcherPriority.ContextIdle);
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSynchronizationContextSends()
    {
        return AnalyzerTestRunner.VerifyAsync<LegacyThreadSwitchingAnalyzer>("""
            using System.Threading;

            class Test
            {
                void Foo()
                {
                    SynchronizationContext.Current.{|E128301:Send|}(s => { }, null);
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSynchronizationContextPosts()
    {
        return AnalyzerTestRunner.VerifyAsync<LegacyThreadSwitchingAnalyzer>("""
            using System.Threading;

            class Test
            {
                void Foo()
                {
                    SynchronizationContext.Current.{|E128301:Post|}(s => { }, null);
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenOverriddenPostIsCalledThroughDerivedContext()
    {
        return AnalyzerTestRunner.VerifyAsync<LegacyThreadSwitchingAnalyzer>("""
            using System.Threading;

            class MyContext : SynchronizationContext
            {
                public override void Post(SendOrPostCallback d, object state) { }
            }

            class Test
            {
                void Foo(MyContext context)
                {
                    context.{|E128301:Post|}(s => { }, null);
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenDispatcherDerivedTypeInvokes()
    {
        return AnalyzerTestRunner.VerifyAsync<LegacyThreadSwitchingAnalyzer>("""
            using System.Windows.Threading;

            class MyDispatcher : Dispatcher { }

            class Test
            {
                void Foo(MyDispatcher dispatcher)
                {
                    dispatcher.{|E128301:InvokeAsync|}(delegate { }, DispatcherPriority.Normal);
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheThreadingLibraryIsAbsent()
    {
        return AnalyzerTestRunner.VerifyAsync<LegacyThreadSwitchingAnalyzer>("""
            using System.Threading;
            using System.Windows.Threading;

            class Test
            {
                void Foo(Dispatcher dispatcher)
                {
                    dispatcher.Invoke(delegate { }, DispatcherPriority.Normal);
                    SynchronizationContext.Current.Post(s => { }, null);
                }
            }
            """ + LegacyApiStubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenDispatcherMemberIsNotLegacySwitching()
    {
        return AnalyzerTestRunner.VerifyAsync<LegacyThreadSwitchingAnalyzer>("""
            using System.Windows.Threading;

            class Test
            {
                bool Foo() => Dispatcher.CurrentDispatcher.CheckAccess();
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenThreadHelperMemberIsNotLegacySwitching()
    {
        return AnalyzerTestRunner.VerifyAsync<LegacyThreadSwitchingAnalyzer>("""
            using Microsoft.VisualStudio.Shell;

            class Test
            {
                void Foo()
                {
                    ThreadHelper.Generic.ThrowIfNotOnUIThread();
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenSynchronizationContextMemberIsNotLegacySwitching()
    {
        return AnalyzerTestRunner.VerifyAsync<LegacyThreadSwitchingAnalyzer>("""
            using System.Threading;

            class Test
            {
                SynchronizationContext Foo() => SynchronizationContext.Current.CreateCopy();
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenUserTypeSharesTheDispatcherName()
    {
        return AnalyzerTestRunner.VerifyAsync<LegacyThreadSwitchingAnalyzer>("""
            namespace Contoso
            {
                class Dispatcher
                {
                    public void Invoke(System.Action action) { }
                    public void Post(System.Action action) { }
                }

                class Test
                {
                    void Foo(Dispatcher dispatcher)
                    {
                        dispatcher.Invoke(() => { });
                        dispatcher.Post(() => { });
                    }
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenPostIsOnlyNamed()
    {
        return AnalyzerTestRunner.VerifyAsync<LegacyThreadSwitchingAnalyzer>("""
            using System.Threading;

            class Test
            {
                string Foo() => nameof(SynchronizationContext.Post);
            }
            """ + Stubs);
    }
}
