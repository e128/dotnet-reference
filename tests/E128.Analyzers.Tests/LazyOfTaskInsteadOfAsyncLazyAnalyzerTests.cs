using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class LazyOfTaskInsteadOfAsyncLazyAnalyzerTests
{
    private const string ThreadingStubs = """
        namespace Microsoft.VisualStudio.Threading
        {
            public sealed class AsyncLazy<T>
            {
                public AsyncLazy(System.Func<System.Threading.Tasks.Task<T>> valueFactory) { }
            }

            public class JoinableTaskFactory
            {
                public void Run(System.Func<System.Threading.Tasks.Task> asyncMethod) { }

                public T Run<T>(System.Func<System.Threading.Tasks.Task<T>> asyncMethod) => default;
            }
        }

        """;

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<LazyOfTaskInsteadOfAsyncLazyAnalyzer>(
            code,
            options: new AnalyzerTestOptions { Sources = [ThreadingStubs] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLazyOfTaskOfValueIsCreatedInField()
    {
        return VerifyAsync("""
            using System;
            using System.Threading.Tasks;

            class Test
            {
                Lazy<Task<int>> t = new {|E128306:Lazy<Task<int>>|}();
                Lazy<Task<int>> t2;
                Lazy<int> tInt = new Lazy<int>();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLazyOfTaskOfReferenceTypeIsCreatedInField()
    {
        return VerifyAsync("""
            using System;
            using System.Threading.Tasks;

            class Test
            {
                Lazy<Task<object>> t3 = new {|E128306:Lazy<Task<object>>|}();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLazyOfNonGenericTaskIsCreated()
    {
        return VerifyAsync("""
            using System;
            using System.Threading.Tasks;

            class Test
            {
                Lazy<Task> t3 = new {|E128306:Lazy<Task>|}();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLazyOfTaskIsCreatedInLocalVariable()
    {
        return VerifyAsync("""
            using System;
            using System.Threading.Tasks;

            class Test
            {
                void Foo()
                {
                    var t4 = new {|E128306:Lazy<Task<object>>|}();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenValueFactoryIsAsyncLambda()
    {
        return VerifyAsync("""
            using System;
            using System.Threading.Tasks;

            class Test
            {
                void Foo()
                {
                    var t4 = new {|E128306:Lazy<Task<int>>|}(async () =>
                    {
                        await Task.Yield();
                        return 3;
                    });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTargetTypedNewCreatesLazyOfTask()
    {
        return VerifyAsync("""
            using System;
            using System.Threading.Tasks;

            class Test
            {
                Lazy<Task<int>> t = {|E128306:new|}(() => Task.FromResult(1));
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenJoinableTaskFactoryRunIsInDelegateValueFactory()
    {
        return VerifyAsync("""
            using System;
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                JoinableTaskFactory jtf;

                void Foo()
                {
                    var t4 = new Lazy<int>(delegate
                    {
                        jtf.{|E128306:Run|}(async delegate
                        {
                            await Task.Yield();
                        });

                        return 3;
                    });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenJoinableTaskFactoryRunIsInLambdaValueFactory()
    {
        return VerifyAsync("""
            using System;
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                JoinableTaskFactory jtf;

                void Foo()
                {
                    var t4 = new Lazy<int>(() =>
                    {
                        jtf.{|E128306:Run|}(async delegate
                        {
                            await Task.Yield();
                        });

                        return 3;
                    });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenGenericRunIsInExpressionBodiedValueFactory()
    {
        return VerifyAsync("""
            using System;
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                JoinableTaskFactory jtf;

                void Foo()
                {
                    var t4 = new Lazy<int>(() => jtf.{|E128306:Run|}(async delegate
                    {
                        await Task.Yield();
                        return 3;
                    }));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenRunIsInValueFactoryOfTargetTypedLazy()
    {
        return VerifyAsync("""
            using System;
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                static JoinableTaskFactory jtf;

                Lazy<int> t = new(() => jtf.{|E128306:Run|}(async delegate
                {
                    await Task.Yield();
                    return 3;
                }));
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLazyTypeArgumentIsNotATask()
    {
        return VerifyAsync("""
            using System;
            using System.Threading.Tasks;

            class Test
            {
                Lazy<int> a = new Lazy<int>(() => 1);
                Lazy<string> b = new Lazy<string>(() => "x");
                Lazy<ValueTask<int>> c = new Lazy<ValueTask<int>>();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenValueFactoryIsMethodGroup()
    {
        return VerifyAsync("""
            using System;
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                JoinableTaskFactory jtf;

                void Foo()
                {
                    var t4 = new Lazy<int>(LazyValueFactory);
                }

                int LazyValueFactory()
                {
                    jtf.Run(async delegate
                    {
                        await Task.Yield();
                    });

                    return 3;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRunSitsInNestedFunctionOfValueFactory()
    {
        return VerifyAsync("""
            using System;
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                JoinableTaskFactory jtf;

                void Foo()
                {
                    var t4 = new Lazy<Action>(() => () => jtf.Run(async delegate
                    {
                        await Task.Yield();
                    }));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRunIsOutsideAnyLazyValueFactory()
    {
        return VerifyAsync("""
            using System;
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                JoinableTaskFactory jtf;

                int Foo()
                {
                    return jtf.Run(async delegate
                    {
                        await Task.Yield();
                        return 3;
                    });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRunBelongsToAnotherType()
    {
        return VerifyAsync("""
            using System;

            class Runner
            {
                public int Run(Func<int> work) => work();
            }

            class Test
            {
                Runner runner;

                void Foo()
                {
                    var t4 = new Lazy<int>(() => runner.Run(() => 3));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAsyncLazyIsUsed()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                AsyncLazy<int> lazy = new AsyncLazy<int>(async () =>
                {
                    await Task.Yield();
                    return 3;
                });
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenUserTypeShadowsLazy()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;

            class Lazy<T>
            {
                public Lazy() { }
            }

            class Test
            {
                Lazy<Task<int>> t = new Lazy<Task<int>>();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenVsThreadingIsNotReferenced()
    {
        return AnalyzerTestRunner.VerifyAsync<LazyOfTaskInsteadOfAsyncLazyAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            class Test
            {
                Lazy<Task<int>> t = new Lazy<Task<int>>();
            }
            """);
    }
}
