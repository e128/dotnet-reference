using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class AsyncLambdaAtSyncOverloadCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<AsyncLambdaAtSyncOverloadAnalyzer, AsyncLambdaAtSyncOverloadCodeFixProvider>(
            source,
            fixedCode,
            options: CodeFixTestRunner.StrictWarnings);
    }

    private static Task VerifyNoFixAsync(string source)
    {
        return CodeFixTestRunner.NoFixAsync<AsyncLambdaAtSyncOverloadAnalyzer, AsyncLambdaAtSyncOverloadCodeFixProvider>(source);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StatementInAsyncMethod_AwaitsTheAsyncOverload()
    {
        return VerifyFixAsync(
            """
            using System;
            using System.Threading.Tasks;
            class C
            {
                void Run(Func<Task> action) { }
                Task RunAsync(Func<Task> action) { return action(); }
                async Task M()
                {
                    await Task.Delay(1);
                    {|E128369:Run(async () => { await Task.Delay(1); })|};
                }
            }
            """,
            """
            using System;
            using System.Threading.Tasks;
            class C
            {
                void Run(Func<Task> action) { }
                Task RunAsync(Func<Task> action) { return action(); }
                async Task M()
                {
                    await Task.Delay(1);
                    await RunAsync(async () => { await Task.Delay(1); });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ReceiverCall_KeepsTheReceiver()
    {
        return VerifyFixAsync(
            """
            using System;
            using System.Threading.Tasks;
            class Runner
            {
                public void Run(Func<Task> action) { }
                public Task RunAsync(Func<Task> action) { return action(); }
            }
            class C
            {
                async Task M(Runner runner)
                {
                    await Task.Delay(1);
                    {|E128369:runner.Run(async () => { await Task.Delay(1); })|};
                }
            }
            """,
            """
            using System;
            using System.Threading.Tasks;
            class Runner
            {
                public void Run(Func<Task> action) { }
                public Task RunAsync(Func<Task> action) { return action(); }
            }
            class C
            {
                async Task M(Runner runner)
                {
                    await Task.Delay(1);
                    await runner.RunAsync(async () => { await Task.Delay(1); });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SynchronousMethod_NoFixOffered()
    {
        return VerifyNoFixAsync("""
            using System;
            using System.Threading.Tasks;
            class C
            {
                void Run(Func<Task> action) { }
                Task RunAsync(Func<Task> action) { return action(); }
                void M()
                {
                    {|E128369:Run(async () => { await Task.Delay(1); })|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NonStatementCall_NoFixOffered()
    {
        return VerifyNoFixAsync("""
            using System;
            using System.Threading.Tasks;
            class C
            {
                int Run(Func<Task> action) { return 0; }
                Task<int> RunAsync(Func<Task> action) { return Task.FromResult(0); }
                async Task M()
                {
                    await Task.Delay(1);
                    var result = {|E128369:Run(async () => { await Task.Delay(1); })|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AsyncOverloadReturningVoid_NoFixOffered()
    {
        return VerifyNoFixAsync("""
            using System;
            using System.Threading.Tasks;
            class C
            {
                void Run(Func<Task> action) { }
                void RunAsync(Func<Task> action) { }
                async Task M()
                {
                    await Task.Delay(1);
                    {|E128369:Run(async () => { await Task.Delay(1); })|};
                }
            }
            """);
    }
}
