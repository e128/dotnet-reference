using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

/// <summary>
///     E128304 parity fixtures. Each reported shape mirrors a public VSTHRD004 case. The test
///     compilations declare the JoinableTaskFactory types as source stubs, because the test
///     project does not reference Microsoft.VisualStudio.Threading.
/// </summary>
public sealed class UnawaitedSwitchToMainThreadAnalyzerTests
{
    internal const string Stubs = """

        namespace Microsoft.VisualStudio.Threading
        {
            internal class JoinableTaskFactory
            {
                public void Run(System.Func<System.Threading.Tasks.Task> asyncMethod) { }

                public T Run<T>(System.Func<System.Threading.Tasks.Task<T>> asyncMethod) => default;

                public JoinableTask RunAsync(System.Func<System.Threading.Tasks.Task> asyncMethod) => null;

                public JoinableTask<T> RunAsync<T>(System.Func<System.Threading.Tasks.Task<T>> asyncMethod) => null;

                public MainThreadAwaitable SwitchToMainThreadAsync(bool alwaysYield = false) => default;

                public MainThreadAwaitable SwitchToMainThreadAsync(System.Threading.CancellationToken cancellationToken) => default;

                internal readonly struct MainThreadAwaitable
                {
                    public MainThreadAwaiter GetAwaiter() => default;
                }

                internal readonly struct MainThreadAwaiter : System.Runtime.CompilerServices.INotifyCompletion
                {
                    public bool IsCompleted => true;

                    public void OnCompleted(System.Action continuation) { }

                    public void GetResult() { }
                }
            }

            /// <summary>A task that joins the main thread.</summary>
            public class JoinableTask
            {
                /// <summary>Gets the wrapped task.</summary>
                public System.Threading.Tasks.Task Task => null;

                /// <summary>Blocks until the task completes.</summary>
                public void Join() { }

                /// <summary>Gets the awaiter.</summary>
                public System.Runtime.CompilerServices.TaskAwaiter GetAwaiter() => default;
            }

            /// <summary>A task that joins the main thread and returns a value.</summary>
            public class JoinableTask<T> : JoinableTask
            {
                /// <summary>Gets the typed awaiter.</summary>
                public new System.Runtime.CompilerServices.TaskAwaiter<T> GetAwaiter() => default;
            }

            internal static class AwaitExtensions
            {
                public static System.Runtime.CompilerServices.YieldAwaitable NoThrowAwaitable(
                    this JoinableTaskFactory.MainThreadAwaitable awaitable) => System.Threading.Tasks.Task.Yield();
            }
        }
        """;

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSyncMethodDiscardsTheSwitch()
    {
        return AnalyzerTestRunner.VerifyAsync<UnawaitedSwitchToMainThreadAnalyzer>("""
            class Test
            {
                Microsoft.VisualStudio.Threading.JoinableTaskFactory jtf;

                void Foo()
                {
                    jtf.{|E128304:SwitchToMainThreadAsync|}();
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAsyncMethodDiscardsTheSwitch()
    {
        return AnalyzerTestRunner.VerifyAsync<UnawaitedSwitchToMainThreadAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                Microsoft.VisualStudio.Threading.JoinableTaskFactory jtf;

                async Task FooAsync()
                {
                    jtf.{|E128304:SwitchToMainThreadAsync|}();
                    await Task.Yield();
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLambdaExpressionBodyDiscardsTheSwitch()
    {
        return AnalyzerTestRunner.VerifyAsync<UnawaitedSwitchToMainThreadAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                Microsoft.VisualStudio.Threading.JoinableTaskFactory jtf;

                async Task FooAsync()
                {
                    System.Action discard = () => jtf.{|E128304:SwitchToMainThreadAsync|}();
                    await Task.Yield();
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnonymousDelegateDiscardsTheSwitch()
    {
        return AnalyzerTestRunner.VerifyAsync<UnawaitedSwitchToMainThreadAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                Microsoft.VisualStudio.Threading.JoinableTaskFactory jtf;

                async Task FooAsync()
                {
                    await Task.Run(delegate { jtf.{|E128304:SwitchToMainThreadAsync|}(); });
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTaskReturningSyncMethodDiscardsTheSwitch()
    {
        return AnalyzerTestRunner.VerifyAsync<UnawaitedSwitchToMainThreadAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                Microsoft.VisualStudio.Threading.JoinableTaskFactory jtf;

                Task FooAsync()
                {
                    jtf.{|E128304:SwitchToMainThreadAsync|}();
                    return Task.CompletedTask;
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenCancellationTokenOverloadIsDiscarded()
    {
        return AnalyzerTestRunner.VerifyAsync<UnawaitedSwitchToMainThreadAnalyzer>("""
            using System.Threading;
            using System.Threading.Tasks;

            class Test
            {
                Microsoft.VisualStudio.Threading.JoinableTaskFactory jtf;

                async Task FooAsync(CancellationToken token)
                {
                    jtf.{|E128304:SwitchToMainThreadAsync|}(token);
                    await Task.Yield();
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenDerivedFactoryDiscardsTheSwitch()
    {
        return AnalyzerTestRunner.VerifyAsync<UnawaitedSwitchToMainThreadAnalyzer>("""
            class MyFactory : Microsoft.VisualStudio.Threading.JoinableTaskFactory { }

            class Test
            {
                void Foo(MyFactory factory)
                {
                    factory.{|E128304:SwitchToMainThreadAsync|}();
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenVoidExpressionBodiedMembersDiscardTheSwitch()
    {
        return AnalyzerTestRunner.VerifyAsync<UnawaitedSwitchToMainThreadAnalyzer>("""
            class Test
            {
                Microsoft.VisualStudio.Threading.JoinableTaskFactory jtf;

                void Foo() => jtf.{|E128304:SwitchToMainThreadAsync|}();

                void Bar()
                {
                    void Local() => jtf.{|E128304:SwitchToMainThreadAsync|}();
                    Local();
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnExpressionBodyReturnsTheAwaitable()
    {
        return AnalyzerTestRunner.VerifyAsync<UnawaitedSwitchToMainThreadAnalyzer>("""
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                JoinableTaskFactory jtf;

                JoinableTaskFactory.MainThreadAwaitable Foo() => jtf.SwitchToMainThreadAsync();
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheSwitchIsAwaited()
    {
        return AnalyzerTestRunner.VerifyAsync<UnawaitedSwitchToMainThreadAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                Microsoft.VisualStudio.Threading.JoinableTaskFactory jtf;

                async Task FooAsync()
                {
                    await jtf.SwitchToMainThreadAsync();
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheSwitchIsAwaitedThroughNoThrowAwaitable()
    {
        return AnalyzerTestRunner.VerifyAsync<UnawaitedSwitchToMainThreadAnalyzer>("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                JoinableTaskFactory jtf;

                async Task FooAsync()
                {
                    await jtf.SwitchToMainThreadAsync().NoThrowAwaitable();
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheAwaitableIsStoredAndAwaitedLater()
    {
        return AnalyzerTestRunner.VerifyAsync<UnawaitedSwitchToMainThreadAnalyzer>("""
            using System.Threading.Tasks;

            class Test
            {
                Microsoft.VisualStudio.Threading.JoinableTaskFactory jtf;

                async Task FooAsync()
                {
                    var awaitable = jtf.SwitchToMainThreadAsync();
                    await awaitable;
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheResultIsDiscardedExplicitly()
    {
        return AnalyzerTestRunner.VerifyAsync<UnawaitedSwitchToMainThreadAnalyzer>("""
            class Test
            {
                Microsoft.VisualStudio.Threading.JoinableTaskFactory jtf;

                void Foo()
                {
                    _ = jtf.SwitchToMainThreadAsync();
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnotherTypeDeclaresTheSameMethodName()
    {
        return AnalyzerTestRunner.VerifyAsync<UnawaitedSwitchToMainThreadAnalyzer>("""
            class FakeFactory
            {
                public void SwitchToMainThreadAsync() { }
            }

            class Test
            {
                void Foo(FakeFactory factory)
                {
                    factory.SwitchToMainThreadAsync();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAJoinableTaskFactoryInAnotherNamespaceDeclaresTheMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<UnawaitedSwitchToMainThreadAnalyzer>("""
            namespace Contoso
            {
                class JoinableTaskFactory
                {
                    public void SwitchToMainThreadAsync() { }
                }

                class Test
                {
                    void Foo(JoinableTaskFactory factory)
                    {
                        factory.SwitchToMainThreadAsync();
                    }
                }
            }
            """);
    }
}
