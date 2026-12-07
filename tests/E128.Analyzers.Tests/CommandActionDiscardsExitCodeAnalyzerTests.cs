using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class CommandActionDiscardsExitCodeAnalyzerTests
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

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<CommandActionDiscardsExitCodeAnalyzer>(Stub + "\n" + code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheAsyncActionDiscardsAnAwaitedExitCode()
    {
        return VerifyAsync("""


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
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheAsyncActionDiscardsABareAwait()
    {
        return VerifyAsync("""


                           class C
                           {
                               static Task<int> HandleAsync(CancellationToken cancellationToken) => Task.FromResult(1);

                               void M(Command command)
                               {
                                   command.SetAction(async (parseResult, cancellationToken) =>
                                   {
                                       {|E128297:await HandleAsync(cancellationToken)|};
                                   });
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheActionReturnsTheExitCode()
    {
        return VerifyAsync("""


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
    public Task Silent_WhenTheActionAwaitsANonGenericTask()
    {
        return VerifyAsync("""


                           class C
                           {
                               static Task HandleAsync(CancellationToken cancellationToken) => Task.CompletedTask;

                               void M(Command command)
                               {
                                   command.SetAction(async (parseResult, cancellationToken) =>
                                   {
                                       await HandleAsync(cancellationToken);
                                   });
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForANonCommandSetAction()
    {
        return VerifyAsync("""
                           class Mine
                           {
                               public void SetAction(Func<Task> action) { }
                           }

                           class C
                           {
                               static Task<int> HandleAsync() => Task.FromResult(1);

                               void M(Mine mine)
                               {
                                   mine.SetAction(() => HandleAsync());
                               }
                           }
                           """);
    }
}
