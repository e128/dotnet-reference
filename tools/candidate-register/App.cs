using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace CandidateRegister;

internal static class App
{
    internal static async Task<ToolResult> RunAsync(string[] args)
    {
        var options = ToolOptions.TryParse(args, out var error);
        if (options is null)
        {
            return new ToolResult(2, string.Empty, $"{error}\n{ToolOptions.HelpText}\n");
        }

        return options.Kind switch
        {
            CommandKind.Help => new ToolResult(0, ToolOptions.HelpText + "\n", string.Empty),
            CommandKind.SelfTest => await SelfTests.RunAsync().ConfigureAwait(false),
            CommandKind.Search => await RunSearchAsync(options).ConfigureAwait(false),
            CommandKind.Add => await RunAddAsync(options).ConfigureAwait(false),
            _ => new ToolResult(2, string.Empty, "unknown command\n"),
        };
    }

    private static async Task<ToolResult> RunSearchAsync(ToolOptions options)
    {
        var root = RegisterFiles.FindRoot(options.Root);
        if (root is null)
        {
            return MissingRegister();
        }

        var entries = await RegisterFiles.LoadEntriesAsync(root).ConfigureAwait(false);
        var matches = RegisterFiles.Search(entries, options.Terms);
        return new ToolResult(0, ReportWriter.RenderMatches("ok", matches, options.Json), string.Empty);
    }

    private static async Task<ToolResult> RunAddAsync(ToolOptions options)
    {
        var root = RegisterFiles.FindRoot(options.Root);
        if (root is null)
        {
            return MissingRegister();
        }

        var values = new AddValues(
            options.Section,
            options.Pattern,
            options.Source,
            options.Score,
            options.Status,
            options.Notes,
            options.Why,
            options.ClassName,
            options.Lang,
            options.File);
        if (string.Equals(options.Section, "ledger", StringComparison.Ordinal))
        {
            var ledgerOutcome = await RegisterWriter.AddLedgerAsync(root, values, options.DryRun).ConfigureAwait(false);
            return FinishAdd(ledgerOutcome, options.Json);
        }

        if (!options.Force)
        {
            var entries = await RegisterFiles.LoadEntriesAsync(root).ConfigureAwait(false);
            var duplicates = RegisterFiles.FindDuplicates(entries, options.Pattern);
            if (duplicates.Count > 0)
            {
                var output = ReportWriter.RenderMatches("duplicate", duplicates, options.Json);
                if (!options.Json)
                {
                    output += "Pass --force to add the row anyway.\n";
                }

                return new ToolResult(1, output, string.Empty);
            }
        }

        var outcome = await RegisterWriter.AddTableAsync(root, values, options.DryRun).ConfigureAwait(false);
        return FinishAdd(outcome, options.Json);
    }

    private static ToolResult FinishAdd(AddOutcome outcome, bool json)
    {
        return IsSuccessStatus(outcome.Status)
            ? new ToolResult(0, ReportWriter.RenderAdd(outcome, json), string.Empty)
            : new ToolResult(2, string.Empty, outcome.Detail + "\n");
    }

    private static bool IsSuccessStatus(string status)
    {
        HashSet<string> statuses = [with(StringComparer.Ordinal), "added", "would-add", "updated", "would-update"];
        return statuses.Contains(status);
    }

    private static ToolResult MissingRegister()
    {
        return new ToolResult(2, string.Empty, "analyzer-candidates register not found from the current directory\n");
    }
}
