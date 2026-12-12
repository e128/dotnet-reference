#!/usr/bin/env dotnet
#:property PublishAot=false
#:include ToolOptions.cs
#:include ParseState.cs
#:include CommitInfo.cs
#:include ChangedFile.cs
#:include PrBodyData.cs
#:include FileGroups.cs
#:include PrBodyBuilder.cs
#:include PrBodyRenderer.cs
#:include SelfTestReport.cs
#:include SelfTests.cs

using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace PrBody;

internal static class Program
{
    private const int FailureExitCode = 1;
    private const int UsageExitCode = 2;

    private static async Task<int> Main(string[] args)
    {
        if (!ToolOptions.TryParse(args, out var options, out var error) || options is null)
        {
            await Console.Error.WriteLineAsync(error.AsMemory(), CancellationToken.None).ConfigureAwait(false);
            return UsageExitCode;
        }

        if (options.ShowHelp)
        {
            await Console.Out.WriteLineAsync(ToolOptions.HelpText.AsMemory(), CancellationToken.None).ConfigureAwait(false);
            return 0;
        }

        if (options.SelfTest)
        {
            return RunSelfTests();
        }

        var root = PrBodyBuilder.FindRoot();
        if (root is null)
        {
            await Console.Error.WriteLineAsync(
                "Not inside a git repository.".AsMemory(),
                CancellationToken.None).ConfigureAwait(false);
            return UsageExitCode;
        }

        var data = PrBodyBuilder.Build(root, options.BaseRef);
        var markdown = PrBodyRenderer.RenderMarkdown(data);
        if (options.OutputPath is { Length: > 0 } output)
        {
            var directory = Path.GetDirectoryName(output);
            if (!string.IsNullOrEmpty(directory))
            {
                _ = Directory.CreateDirectory(directory);
            }

            await File.WriteAllTextAsync(output, markdown, CancellationToken.None).ConfigureAwait(false);
            if (!options.Json)
            {
                await Console.Out.WriteLineAsync(output.AsMemory(), CancellationToken.None).ConfigureAwait(false);
                return 0;
            }
        }

        if (options.Json)
        {
            await Console.Out.WriteLineAsync(
                PrBodyRenderer.RenderJson(data).AsMemory(),
                CancellationToken.None).ConfigureAwait(false);
            return 0;
        }

        await Console.Out.WriteLineAsync(markdown.AsMemory(), CancellationToken.None).ConfigureAwait(false);
        return 0;
    }

    private static int RunSelfTests()
    {
        var report = SelfTests.Run();
        foreach (var detail in report.Details)
        {
            Console.WriteLine(detail);
        }

        Console.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"{report.Passed} passed, {report.Failed} failed"));
        return report.Success ? 0 : FailureExitCode;
    }
}
