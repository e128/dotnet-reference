using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BlockingWaitInSynchronousFunctionAnalyzerTests
{
    private const string Builder = """
        using System;
        using System.Linq.Expressions;
        using System.Threading;
        using System.Threading.Tasks;

        public interface IRepository
        {
            Task<bool> ExistsAsync(string name, CancellationToken ct);
        }

        public class Builder<T>
        {
        }

        public static class Rules
        {
            public static Builder<T> Must<T>(this Builder<T> builder, Func<T, bool> predicate) => builder;

            public static Builder<T> MustAsync<T>(this Builder<T> builder, Func<T, CancellationToken, Task<bool>> predicate) => builder;

            public static Builder<T> Never<T>(this Builder<T> builder, Func<T, bool> predicate) => builder;

            public static Builder<T> Tree<T>(this Builder<T> builder, Expression<Action<T>> predicate) => builder;

            public static Builder<T> TreeAsync<T>(this Builder<T> builder, Func<T, CancellationToken, Task<bool>> predicate) => builder;

            public static Builder<T> MustTask<T>(this Builder<T> builder, Func<T, Task> predicate) => builder;

            public static Builder<T> Slow<T>(this Builder<T> builder, Func<T, bool> predicate) => builder;

            public static Builder<T> SlowAsync<T>(this Builder<T> builder, string name) => builder;
        }

        """;

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenALambdaWithAnAsyncSiblingWaits()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingWaitInSynchronousFunctionAnalyzer>(Builder + """
            class V
            {
                void M(Builder<string> rule, IRepository repo)
                {
                    rule.Must(n =>
                    {
                        {|E128386:repo.ExistsAsync(n, default).Wait()|};
                        return true;
                    });
                    rule.Must(n =>
                    {
                        {|E128386:repo.ExistsAsync(n, default).Wait(10)|};
                        return true;
                    });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAPrivateOrInternalFunctionWaits()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingWaitInSynchronousFunctionAnalyzer>(Builder + """
            class V
            {
                private bool Lookup(IRepository repo, string name)
                {
                    {|E128386:repo.ExistsAsync(name, default).Wait()|};
                    return true;
                }

                internal void Run(IRepository repo)
                {
                    {|E128386:repo.ExistsAsync("a", default).Wait()|};
                }

                private static void Helper(Task work) => {|E128386:work.Wait()|};
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAPublicMemberSitsInAnInternalType()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingWaitInSynchronousFunctionAnalyzer>(Builder + """
            internal class V
            {
                public void Run(IRepository repo)
                {
                    {|E128386:repo.ExistsAsync("a", default).Wait()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenGetResultIsTheBlockingCall()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingWaitInSynchronousFunctionAnalyzer>(Builder + """
            class V
            {
                void M(Builder<string> rule, IRepository repo)
                {
                    rule.Must(n => repo.ExistsAsync(n, default).GetAwaiter().GetResult());
                }

                private bool Lookup(IRepository repo)
                {
                    return repo.ExistsAsync("a", default).GetAwaiter().GetResult();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_OnTheAsyncOverloadOrAwaitingCallback()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingWaitInSynchronousFunctionAnalyzer>(Builder + """
            class V
            {
                void M(Builder<string> rule, IRepository repo)
                {
                    rule.MustAsync((n, ct) => repo.ExistsAsync(n, ct));
                    rule.MustAsync(async (n, ct) => await repo.ExistsAsync(n, ct));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WithoutAnAsyncSiblingOrInAnExpressionTree()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingWaitInSynchronousFunctionAnalyzer>(Builder + """
            class V
            {
                void M(Builder<string> rule, IRepository repo)
                {
                    rule.Never(n =>
                    {
                        repo.ExistsAsync(n, default).Wait();
                        return true;
                    });
                    rule.Tree(n => repo.ExistsAsync(n, default).Wait());
                    Task.Run(() => repo.ExistsAsync("a", default).Wait());
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_OnVisiblePublicProtectedOverridesAndInterfaces()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingWaitInSynchronousFunctionAnalyzer>(Builder + """
            interface IRunner
            {
                void Run(IRepository repo);
            }

            abstract class Base
            {
                protected abstract void Execute(IRepository repo);
            }

            public class Visible
            {
                public void Run(IRepository repo) => repo.ExistsAsync("a", default).Wait();

                protected void Guard(IRepository repo) => repo.ExistsAsync("a", default).Wait();
            }

            class V : Base, IRunner
            {
                public void Run(IRepository repo) => repo.ExistsAsync("a", default).Wait();

                protected override void Execute(IRepository repo) => repo.ExistsAsync("a", default).Wait();
            }

            class ExplicitRunner : IRunner
            {
                void IRunner.Run(IRepository repo) => repo.ExistsAsync("a", default).Wait();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_InConstructorsAccessorsEntryPointsFinalizersAndLocalFunctions()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingWaitInSynchronousFunctionAnalyzer>(Builder + """
            class V
            {
                V(IRepository repo)
                {
                    repo.ExistsAsync("a", default).Wait();
                }

                private bool Ready
                {
                    get
                    {
                        Task.Run(() => true).Wait();
                        return true;
                    }
                }

                static void Main()
                {
                    Task.Delay(1).Wait();
                }

                ~V()
                {
                    Task.Delay(1).Wait();
                }

                void M(IRepository repo)
                {
                    void Local() => repo.ExistsAsync("a", default).Wait();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheFunctionReturnsTaskOrIsAsync()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingWaitInSynchronousFunctionAnalyzer>(Builder + """
            class V
            {
                private Task<bool> Lookup(IRepository repo)
                {
                    repo.ExistsAsync("a", default).Wait();
                    return Task.FromResult(true);
                }

                private async Task<bool> Other(IRepository repo)
                {
                    repo.ExistsAsync("a", default).Wait();
                    return await Task.FromResult(true);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLambdaReturnsAPassthroughTask()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingWaitInSynchronousFunctionAnalyzer>(Builder + """
            class V
            {
                void M(Builder<string> rule, IRepository repo)
                {
                    rule.MustTask(n =>
                    {
                        repo.ExistsAsync(n, default).Wait();
                        return Task.CompletedTask;
                    });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAsyncSiblingDoesNotTakeATaskDelegate()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingWaitInSynchronousFunctionAnalyzer>(Builder + """
            class V
            {
                void M(Builder<string> rule, IRepository repo)
                {
                    rule.Slow(n =>
                    {
                        repo.ExistsAsync(n, default).Wait();
                        return true;
                    });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForOtherWaitMethodsAndStatics()
    {
        return AnalyzerTestRunner.VerifyAsync<BlockingWaitInSynchronousFunctionAnalyzer>(Builder + """
            class Handle
            {
                public void Wait() { }
            }

            class V
            {
                private void M(Handle handle, Task work)
                {
                    handle.Wait();
                    _ = work.IsCompleted;
                }

                private void Statics()
                {
                    Task.WaitAll(Task.Delay(1));
                    Task.WaitAny(Task.Delay(1));
                }
            }
            """);
    }
}
