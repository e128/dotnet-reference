using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class CommandActionDiscardsExitCodeCodeFixTests
{
    private const string Stub = """
                                using System;
                                using System.CommandLine;
                                using System.Threading;
                                using System.Threading.Tasks;

                                namespace System.CommandLine
                                {
                                    public class ParseResult { }

                                    public class Command
                                    {
                                        public void SetAction(Action<ParseResult> action) { }
                                        public void SetAction(Func<ParseResult, Task> action) { }
                                        public void SetAction(Func<ParseResult, Task<int>> action) { }
                                        public void SetAction(Func<ParseResult, CancellationToken, Task> action) { }
                                        public void SetAction(Func<ParseResult, CancellationToken, Task<int>> action) { }
                                    }
                                }
                                """;

    [Fact]
    [Trait("Category", "CI")]
    public Task ReturnsTheAwaitedExitCode()
    {
        return VerifyFixAsync(
            """


            class C
            {
                static Task<int> HandleAsync(CancellationToken cancellationToken) => Task.FromResult(1);

                void M(Command command)
                {
                    command.SetAction(async (parseResult, cancellationToken) =>
                    {
                        _ = {|E128297:await HandleAsync(cancellationToken)|};
                    });
                }
            }
            """,
            """


            class C
            {
                static Task<int> HandleAsync(CancellationToken cancellationToken) => Task.FromResult(1);

                void M(Command command)
                {
                    command.SetAction(async (parseResult, cancellationToken) =>
                    {
                        return await HandleAsync(cancellationToken);
                    });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheDiscardIsNotTheLastStatement()
    {
        return CodeFixTestRunner.NoFixAsync<CommandActionDiscardsExitCodeAnalyzer, CommandActionDiscardsExitCodeCodeFixProvider>(
            Stub + "\n" + """


            class C
            {
                static Task<int> HandleAsync(CancellationToken cancellationToken) => Task.FromResult(1);
                static void DoMore() { }

                void M(Command command)
                {
                    command.SetAction(async (parseResult, cancellationToken) =>
                    {
                        _ = {|E128297:await HandleAsync(cancellationToken)|};
                        DoMore();
                    });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheLambdaHasAVoidReturn()
    {
        return CodeFixTestRunner.NoFixAsync<CommandActionDiscardsExitCodeAnalyzer, CommandActionDiscardsExitCodeCodeFixProvider>(
            Stub + "\n" + """


            class C
            {
                static Task<int> HandleAsync(CancellationToken cancellationToken) => Task.FromResult(1);

                void M(Command command)
                {
                    command.SetAction(async (parseResult, cancellationToken) =>
                    {
                        if (parseResult is null)
                        {
                            return;
                        }

                        _ = {|E128297:await HandleAsync(cancellationToken)|};
                    });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheDiscardIsTheLastStatementOfANestedBlock()
    {
        return CodeFixTestRunner.NoFixAsync<CommandActionDiscardsExitCodeAnalyzer, CommandActionDiscardsExitCodeCodeFixProvider>(
            Stub + "\n" + """


            class C
            {
                static Task<int> HandleAsync(CancellationToken cancellationToken) => Task.FromResult(1);

                void M(Command command)
                {
                    command.SetAction(async (parseResult, cancellationToken) =>
                    {
                        if (parseResult is not null)
                        {
                            _ = {|E128297:await HandleAsync(cancellationToken)|};
                        }
                    });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheAwaitedTaskIsNotATaskOfInt()
    {
        return CodeFixTestRunner.NoFixAsync<CommandActionDiscardsExitCodeAnalyzer, CommandActionDiscardsExitCodeCodeFixProvider>(
            Stub + "\n" + """


            class C
            {
                static Task<string> HandleAsync(CancellationToken cancellationToken) => Task.FromResult("done");

                void M(Command command)
                {
                    command.SetAction(async (parseResult, cancellationToken) =>
                    {
                        _ = {|E128297:await HandleAsync(cancellationToken)|};
                    });
                }
            }
            """);
    }

    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<CommandActionDiscardsExitCodeAnalyzer, CommandActionDiscardsExitCodeCodeFixProvider>(
            Stub + "\n" + source,
            Stub + "\n" + fixedCode);
    }
}
