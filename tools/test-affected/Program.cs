#!/usr/bin/env dotnet
#:property PublishAot=false
#:include ToolOptions.cs
#:include ParseState.cs
#:include RepoPath.cs
#:include GitChangeSet.cs
#:include TestFile.cs
#:include TestFileIndex.cs
#:include MappingResult.cs
#:include AffectedTestMap.cs
#:include SelfTestCase.cs
#:include SelfTestReport.cs
#:include SelfTests.cs

using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace TestAffected;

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

        var root = GitChangeSet.FindRoot();
        if (root is null)
        {
            await Console.Error.WriteLineAsync(
                "Not inside a git repository.".AsMemory(),
                CancellationToken.None).ConfigureAwait(false);
            return UsageExitCode;
        }

        var paths = options.Selected.IsEmpty
            ? GitChangeSet.ChangedPaths(root, options.BaseRef, options.Staged)
            : options.Selected;
        var index = await TestFileIndex.LoadAsync(root, Path.Combine(root, "tests")).ConfigureAwait(false);
        var result = AffectedTestMap.Map(paths, index);

        if (options.Strict && !result.Unmapped.IsEmpty)
        {
            ReportUnmapped(result);
            return FailureExitCode;
        }

        WriteResult(result, options.Json);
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

    private static void ReportUnmapped(MappingResult result)
    {
        Console.Error.WriteLine("No test mapping for:");
        foreach (var path in result.Unmapped)
        {
            Console.Error.WriteLine($"  {path}");
        }
    }

    private static void WriteResult(MappingResult result, bool json)
    {
        if (json)
        {
            Console.WriteLine(result.ToJson());
            return;
        }

        foreach (var name in result.Classes)
        {
            Console.WriteLine(name);
        }

        if (result.Fallback)
        {
            Console.WriteLine("--all");
        }

        foreach (var path in result.Unmapped)
        {
            Console.Error.WriteLine($"warning: no test mapping for {path}; the wrapper runs the full suite");
        }
    }
}
