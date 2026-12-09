using System;
using System.CommandLine;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using E128.Reference.Core;
using E128.Reference.Core.Models;
using E128.Reference.Core.Repositories;
using E128.Reference.Core.Services;

namespace E128.Reference.Cli;

internal static class CliApp
{
    internal const int SuccessExitCode = 0;
    internal const int ExpectedFailureExitCode = 1;
    internal const int UnknownResultExitCode = 2;

    internal static Task<int> RunAsync(string[] args, CancellationToken cancellationToken)
    {
        return CreateRootCommand().Parse(args).InvokeAsync(cancellationToken: cancellationToken);
    }

    internal static RootCommand CreateRootCommand()
    {
        var nameOption = new Option<string?>("--name") { Description = "The name to greet" };
        nameOption.Aliases.Add("-n");

        var rootCommand = new RootCommand("E128 Reference CLI — hello world with System.CommandLine") { nameOption };

        var service = new GreetingService(new Greeter(), new InMemoryGreetingRepository(), TimeProvider.System);

        rootCommand.SetAction(async (parseResult, cancellationToken) =>
        {
            var name = parseResult.GetValue(nameOption);
            var configuration = parseResult.InvocationConfiguration;
            var result = await service.GreetAsync(new GreetingRequest(name), cancellationToken);

            var (writer, text, exitCode) = MapResult(result, configuration);

            await writer.WriteLineAsync(text, cancellationToken);
            return exitCode;
        });

        return rootCommand;
    }

    internal static (TextWriter Writer, string Text, int ExitCode) MapResult(
        GreetingResult? result,
        InvocationConfiguration configuration)
    {
        return result switch
        {
            Greeting greeting => (configuration.Output, greeting.Message, SuccessExitCode),
            GreetingError error => (configuration.Error, error.Message, ExpectedFailureExitCode),
            null => (configuration.Error, "Unknown greeting result.", UnknownResultExitCode)
        };
    }
}
