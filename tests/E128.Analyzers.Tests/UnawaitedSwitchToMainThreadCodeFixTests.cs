using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class UnawaitedSwitchToMainThreadCodeFixTests
{
    private const string Stubs = UnawaitedSwitchToMainThreadAnalyzerTests.Stubs;

    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<UnawaitedSwitchToMainThreadAnalyzer, UnawaitedSwitchToMainThreadCodeFixProvider>(
            source + Stubs,
            fixedCode + Stubs);
    }

    private static Task VerifyNoFixAsync(string source)
    {
        return CodeFixTestRunner.NoFixAsync<UnawaitedSwitchToMainThreadAnalyzer, UnawaitedSwitchToMainThreadCodeFixProvider>(
            source + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_AddsAwait_InAsyncMethod()
    {
        return VerifyFixAsync(
            """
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
            """,
            """
            using System.Threading.Tasks;

            class Test
            {
                Microsoft.VisualStudio.Threading.JoinableTaskFactory jtf;

                async Task FooAsync()
                {
                    await jtf.SwitchToMainThreadAsync();
                    await Task.Yield();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_AddsAwait_InAsyncVoidMethodWithArguments()
    {
        return VerifyFixAsync(
            """
            using System.Threading;

            class Test
            {
                Microsoft.VisualStudio.Threading.JoinableTaskFactory jtf;

                async void Foo(CancellationToken token)
                {
                    jtf.{|E128304:SwitchToMainThreadAsync|}(token);
                }
            }
            """,
            """
            using System.Threading;

            class Test
            {
                Microsoft.VisualStudio.Threading.JoinableTaskFactory jtf;

                async void Foo(CancellationToken token)
                {
                    await jtf.SwitchToMainThreadAsync(token);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_AddsAwait_InAsyncLambda()
    {
        return VerifyFixAsync(
            """
            using System;
            using System.Threading.Tasks;

            class Test
            {
                Microsoft.VisualStudio.Threading.JoinableTaskFactory jtf;

                void Foo()
                {
                    Func<Task> work = async () =>
                    {
                        jtf.{|E128304:SwitchToMainThreadAsync|}();
                        await Task.Yield();
                    };
                }
            }
            """,
            """
            using System;
            using System.Threading.Tasks;

            class Test
            {
                Microsoft.VisualStudio.Threading.JoinableTaskFactory jtf;

                void Foo()
                {
                    Func<Task> work = async () =>
                    {
                        await jtf.SwitchToMainThreadAsync();
                        await Task.Yield();
                    };
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_NotOffered_InSynchronousMethod()
    {
        return VerifyNoFixAsync(
            """
            class Test
            {
                Microsoft.VisualStudio.Threading.JoinableTaskFactory jtf;

                void Foo()
                {
                    jtf.{|E128304:SwitchToMainThreadAsync|}();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_NotOffered_InSynchronousLambdaInsideAsyncMethod()
    {
        return VerifyNoFixAsync(
            """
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
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_NotOffered_InSynchronousAnonymousDelegateInsideAsyncMethod()
    {
        return VerifyNoFixAsync(
            """
            using System.Threading.Tasks;

            class Test
            {
                Microsoft.VisualStudio.Threading.JoinableTaskFactory jtf;

                async Task FooAsync()
                {
                    await Task.Run(delegate { jtf.{|E128304:SwitchToMainThreadAsync|}(); });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_NotOffered_InTaskReturningSynchronousMethod()
    {
        return VerifyNoFixAsync(
            """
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
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_NotOffered_InsideLockStatement()
    {
        return VerifyNoFixAsync(
            """
            using System.Threading.Tasks;

            class Test
            {
                Microsoft.VisualStudio.Threading.JoinableTaskFactory jtf;
                private readonly object _gate = new();

                async Task FooAsync()
                {
                    lock (_gate)
                    {
                        jtf.{|E128304:SwitchToMainThreadAsync|}();
                    }

                    await Task.Yield();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_NotOffered_InsideUnsafeBlock()
    {
        return CodeFixTestRunner.NoFixAsync<UnawaitedSwitchToMainThreadAnalyzer, UnawaitedSwitchToMainThreadCodeFixProvider>(
            """
            using System.Threading.Tasks;

            class Test
            {
                Microsoft.VisualStudio.Threading.JoinableTaskFactory jtf;

                async Task FooAsync()
                {
                    unsafe
                    {
                        jtf.{|E128304:SwitchToMainThreadAsync|}();
                    }

                    await Task.Yield();
                }
            }
            """ + Stubs,
            new CodeFixTestOptions { AllowUnsafe = true });
    }
}
