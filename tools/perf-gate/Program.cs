#!/usr/bin/env dotnet
#:property PublishAot=false
#:include GateCommand.cs
#:include ToolOptions.cs
#:include BenchmarkResult.cs
#:include BenchmarkReportReader.cs
#:include BaselineFile.cs
#:include ComparisonRow.cs
#:include ComparisonReport.cs
#:include Comparator.cs
#:include ReportRenderer.cs
#:include SelfTestReport.cs
#:include SelfTests.cs

using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace PerfGate;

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

        if (options.Help)
        {
            await Console.Out.WriteLineAsync(ToolOptions.Usage.AsMemory(), CancellationToken.None).ConfigureAwait(false);
            return 0;
        }

        return options.Command switch
        {
            GateCommand.Compare => await CompareAsync(options).ConfigureAwait(false),
            GateCommand.WriteBaseline => await WriteBaselineAsync(options).ConfigureAwait(false),
            GateCommand.SelfTest => await RunSelfTestsAsync().ConfigureAwait(false),
            _ => UsageExitCode,
        };
    }

    private static async Task<int> CompareAsync(ToolOptions options)
    {
        var baseline = await BaselineFile.LoadAsync(options.BaselinePath).ConfigureAwait(false);
        var results = await BenchmarkReportReader.ReadDirectoryAsync(options.ResultsDirectory).ConfigureAwait(false);
        var report = Comparator.Compare(baseline, results, options);

        var rendered = options.Json ? ReportRenderer.RenderJson(report) : ReportRenderer.RenderText(report);
        await Console.Out.WriteLineAsync(rendered.AsMemory(), CancellationToken.None).ConfigureAwait(false);
        return report.Failed ? FailureExitCode : 0;
    }

    private static async Task<int> WriteBaselineAsync(ToolOptions options)
    {
        var results = await BenchmarkReportReader.ReadDirectoryAsync(options.ResultsDirectory).ConfigureAwait(false);
        var baseline = new BaselineFile
        {
            Schema = BaselineFile.CurrentSchema,
            Runtime = options.Runtime,
            RecordedAt = options.RecordedAt,
            Commit = options.Commit,
            Job = "ShortRun",
            Results = [.. results.Values.OrderBy(static result => result.Name, StringComparer.Ordinal)],
        };

        await baseline.SaveAsync(options.OutputPath).ConfigureAwait(false);
        var message = string.Create(
            CultureInfo.InvariantCulture,
            $"Wrote baseline {options.OutputPath} ({results.Count} benchmark(s), runtime {options.Runtime})");
        await Console.Out.WriteLineAsync(message.AsMemory(), CancellationToken.None).ConfigureAwait(false);
        return 0;
    }

    private static async Task<int> RunSelfTestsAsync()
    {
        var report = SelfTests.Run();
        foreach (var failure in report.Failures)
        {
            await Console.Error.WriteLineAsync(failure.AsMemory(), CancellationToken.None).ConfigureAwait(false);
        }

        await Console.Out.WriteLineAsync(report.Summary.AsMemory(), CancellationToken.None).ConfigureAwait(false);
        return report.Failed > 0 ? FailureExitCode : 0;
    }
}
