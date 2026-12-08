using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class UnnecessaryAsyncStateMachineCodeFixProviderTests
{
    private const string TplExtensionsStub = """
        namespace Microsoft.VisualStudio.Threading
        {
            public static class TplExtensions
            {
                public static System.Runtime.CompilerServices.ConfiguredTaskAwaitable ConfigureAwaitRunInline(this System.Threading.Tasks.Task task)
                    => task.ConfigureAwait(false);
            }
        }
        """;

    private static Task VerifyFixAsync(string source, string fixedCode, CodeFixTestOptions? options = null)
    {
        return CodeFixTestRunner.RunAsync<UnnecessaryAsyncStateMachineAnalyzer, UnnecessaryAsyncStateMachineCodeFixProvider>(
            source,
            fixedCode,
            options: options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RemovesAsyncAndKeepsTheComment_ForReturnAwait()
    {
        return VerifyFixAsync(
            """
            using System.Threading.Tasks;

            class Test
            {
                Task<string> SomethingElseAsync() => Task.FromResult("result");

                public {|E128325:async|} /* keep this comment */ Task<string> DoSomethingAsync()
                {
                    return await SomethingElseAsync();
                }
            }
            """,
            """
            using System.Threading.Tasks;

            class Test
            {
                Task<string> SomethingElseAsync() => Task.FromResult("result");

                public /* keep this comment */ Task<string> DoSomethingAsync()
                {
                    return SomethingElseAsync();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ReturnsTheTaskAndDropsConfigureAwait_ForAwaitStatement()
    {
        return VerifyFixAsync(
            """
            using System.Threading.Tasks;

            class Test
            {
                Task SomethingElseAsync() => Task.CompletedTask;

                {|E128325:async|} Task DoSomethingAsync()
                {
                    await (SomethingElseAsync().ConfigureAwait(false));
                }
            }
            """,
            """
            using System.Threading.Tasks;

            class Test
            {
                Task SomethingElseAsync() => Task.CompletedTask;

                Task DoSomethingAsync()
                {
                    return SomethingElseAsync();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RemovesAsyncFromAnExpressionBody()
    {
        return VerifyFixAsync(
            """
            using System.Threading.Tasks;

            class Test
            {
                Task<int> GetValueAsync() => Task.FromResult(1);

                {|E128325:async|} Task<int> GetValueWrapperAsync() => await GetValueAsync();
            }
            """,
            """
            using System.Threading.Tasks;

            class Test
            {
                Task<int> GetValueAsync() => Task.FromResult(1);

                Task<int> GetValueWrapperAsync() => GetValueAsync();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RemovesAsyncFromALocalFunction()
    {
        return VerifyFixAsync(
            """
            using System.Threading.Tasks;

            class Test
            {
                Task<int> GetValueAsync() => Task.FromResult(1);

                Task<int> Run()
                {
                    {|E128325:async|} Task<int> Local() => await GetValueAsync();

                    return Local();
                }
            }
            """,
            """
            using System.Threading.Tasks;

            class Test
            {
                Task<int> GetValueAsync() => Task.FromResult(1);

                Task<int> Run()
                {
                    Task<int> Local() => GetValueAsync();

                    return Local();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task DropsConfigureAwaitRunInline()
    {
        return VerifyFixAsync(
            """
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                Task SomethingElseAsync() => Task.CompletedTask;

                {|E128325:async|} Task DoSomethingAsync()
                {
                    await (SomethingElseAsync().ConfigureAwaitRunInline());
                }
            }
            """,
            """
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                Task SomethingElseAsync() => Task.CompletedTask;

                Task DoSomethingAsync()
                {
                    return SomethingElseAsync();
                }
            }
            """,
            new CodeFixTestOptions { Sources = [TplExtensionsStub] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenStatementsPrecedeTheAwait()
    {
        return CodeFixTestRunner.NoFixAsync<UnnecessaryAsyncStateMachineAnalyzer, UnnecessaryAsyncStateMachineCodeFixProvider>(
            """
            using System.Threading.Tasks;

            class Test
            {
                void Prepare()
                {
                }

                Task SomethingElseAsync() => Task.CompletedTask;

                {|E128325:async|} Task DoSomethingAsync()
                {
                    Prepare();
                    await SomethingElseAsync();
                }
            }
            """);
    }
}
