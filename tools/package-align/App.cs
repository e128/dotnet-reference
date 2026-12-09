using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;

namespace PackageAlign;

internal static class App
{
    private const int UsageExitCode = 2;
    private const int FindingsExitCode = 1;

    internal static async Task<ToolResult> RunAsync(string[] args)
    {
        var options = ToolOptions.TryParse(args, out var error);
        if (options is null)
        {
            return new ToolResult(UsageExitCode, string.Empty, $"{error}\n{ToolOptions.HelpText}\n");
        }

        if (options.ShowHelp)
        {
            return new ToolResult(0, $"{ToolOptions.HelpText}\n", string.Empty);
        }

        if (string.Equals(options.Command, "self-test", StringComparison.Ordinal))
        {
            return SelfTests.Run();
        }

        ImmutableArray<string> files;
        try
        {
            files = PropsLocator.Find(options.Targets);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new ToolResult(UsageExitCode, string.Empty, $"error: {exception.Message}\n");
        }

        var scan = await BuildReportsAsync(files, options, CancellationToken.None).ConfigureAwait(false);
        var output = ReportRenderer.Render(scan.Reports, options);
        if (scan.HadError)
        {
            return new ToolResult(UsageExitCode, output, scan.Errors);
        }

        return new ToolResult(ExitCode(scan.Reports, options), output, string.Empty);
    }

    private static async Task<ScanResult> BuildReportsAsync(
        ImmutableArray<string> files,
        ToolOptions options,
        CancellationToken cancellationToken)
    {
        var reports = new List<FileReport>(files.Length);
        var errors = new StringBuilder();
        var hadError = false;

        foreach (var source in files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                reports.Add(await ProcessAsync(source, options, cancellationToken).ConfigureAwait(false));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or XmlException)
            {
                hadError = true;
                errors.Append("error: ").Append(source).Append(": ").AppendLine(exception.Message);
            }
        }

        return new ScanResult(reports, errors.ToString(), hadError);
    }

    private static async Task<FileReport> ProcessAsync(
        string source,
        ToolOptions options,
        CancellationToken cancellationToken)
    {
        var document = await PropsDocument.LoadAsync(source, cancellationToken).ConfigureAwait(false);
        var findings = AlignmentFinder.Find(document.Entries, document.DuplicateIds);
        if (!string.Equals(options.Command, "fix", StringComparison.Ordinal) || findings.IsEmpty)
        {
            return new FileReport(source, findings, []);
        }

        var changes = AlignmentFinder.BuildChanges(findings);
        var rewritten = document.Rewrite(AlignmentFinder.BuildTargets(findings));
        if (!options.DryRun && !string.Equals(rewritten, document.Text, StringComparison.Ordinal))
        {
            await WriteTextAsync(source, rewritten, cancellationToken).ConfigureAwait(false);
        }

        return new FileReport(source, findings, changes);
    }

    private static async Task WriteTextAsync(string source, string text, CancellationToken cancellationToken)
    {
        var bytes = await File.ReadAllBytesAsync(source, cancellationToken).ConfigureAwait(false);
        var hasBom = bytes.Length >= 3
            && bytes[0] is 0xEF
            && bytes[1] is 0xBB
            && bytes[2] is 0xBF;
        await File.WriteAllTextAsync(source, text, new UTF8Encoding(hasBom), cancellationToken).ConfigureAwait(false);
    }

    private static int ExitCode(IReadOnlyList<FileReport> reports, ToolOptions options)
    {
        if (!string.Equals(options.Command, "check", StringComparison.Ordinal))
        {
            return 0;
        }

        foreach (var report in reports)
        {
            if (!report.Findings.IsEmpty)
            {
                return FindingsExitCode;
            }
        }

        return 0;
    }

    private sealed record ScanResult(IReadOnlyList<FileReport> Reports, string Errors, bool HadError);
}
