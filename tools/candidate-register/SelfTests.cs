using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CandidateRegister;

internal static class SelfTests
{
    private const string OldStamp = "*Updated: 2026-01-01T00:00:00Z*";
    private const int MaxSlugLength = 60;
    private const int ShortSlugLength = 10;
    private const int ExpectedEntryCount = 5;

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private const string IndexFixture = """
        # Queue
        *Updated: 2026-01-01T00:00:00Z*

        ## Candidates for Consideration

        | Pattern | Source | Score | Status | Notes |
        |---------|--------|-------|--------|-------|
        | IDisposable pattern alpha | source-a | 3/5 | new | Notes alpha. |

        ## Deferred Candidates

        | Pattern | Source | Score | Status | Notes |
        |---------|--------|-------|--------|-------|
        | Deferred pattern beta | source-b | 2/5 | deferred | Notes beta. |
        """;

    private const string CatalogFixture = """
        # Catalog
        *Updated: 2026-01-01T00:00:00Z*
        ## Catalog

        | ID | Name | Status | Score | Last seen |
        | --- | --- | --- | --- | --- |
        | E128001 | existing-shipped-shape | implemented | 4/5 | 2026-01-01 |
        """;

    private const string SkippedFixture = """
        # Skipped
        *Updated: 2026-01-01T00:00:00Z*

        ## Declined shape gamma
        **Pattern**: skipped pattern gamma
        """;

    private const string CaptureFixture = """
        # Capture
        *Updated: 2026-01-01T00:00:00Z*

        ### Captured: Ledger pattern delta (1/3): score pending
        > **Key**: `ledger-pattern-delta`
        > **Class**: `design`, **Lang**: `cs`, **File**: `(none)`
        > **Pattern**: Ledger pattern delta
        > **Why**: Because.
        > **Source**: `capture 2026-01-01`, occurrence 1 of 3
        """;

    internal static async Task<ToolResult> RunAsync()
    {
        var failures = new List<string>();
        var scratch = Path.Combine(
            Path.GetTempPath(),
            "candidate-register-self-test-" + Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
        var passed = 0;
        try
        {
            await WriteFixtureAsync(scratch).ConfigureAwait(false);
            passed += await SearchTestsAsync(scratch, failures).ConfigureAwait(false);
            passed += await DuplicateTestsAsync(scratch, failures).ConfigureAwait(false);
            passed += ParseTests(scratch, failures);
            passed += await CommandTestsAsync(scratch, failures).ConfigureAwait(false);
            passed += await TableTestsAsync(scratch, failures).ConfigureAwait(false);
            passed += await LedgerTestsAsync(scratch, failures).ConfigureAwait(false);
            passed += FormattingTests(failures);
        }
        finally
        {
            if (Directory.Exists(scratch))
            {
                try
                {
                    Directory.Delete(scratch, recursive: true);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    _ = exception;
                }
            }
        }

        var output = new StringBuilder();
        _ = output.Append("self-test: ")
            .Append(passed.ToString(CultureInfo.InvariantCulture))
            .Append(" passed, ")
            .Append(failures.Count.ToString(CultureInfo.InvariantCulture))
            .AppendLine(" failed");
        foreach (var failure in CollectionsMarshal.AsSpan(failures))
        {
            _ = output.Append("FAIL: ").AppendLine(failure);
        }

        return new ToolResult(failures.Count is 0 ? 0 : 1, output.ToString(), string.Empty);
    }

    private static async Task WriteFixtureAsync(string root)
    {
        var directory = Path.Combine(root, "lode", "dotnet", "analyzer-candidates");
        _ = Directory.CreateDirectory(directory);
        await File.WriteAllTextAsync(Path.Combine(directory, "index.md"), IndexFixture, Utf8NoBom, CancellationToken.None).ConfigureAwait(false);
        await File.WriteAllTextAsync(Path.Combine(directory, "catalog.md"), CatalogFixture, Utf8NoBom, CancellationToken.None).ConfigureAwait(false);
        await File.WriteAllTextAsync(Path.Combine(directory, "skipped-decisions.md"), SkippedFixture, Utf8NoBom, CancellationToken.None).ConfigureAwait(false);
        await File.WriteAllTextAsync(Path.Combine(directory, "capture-ledger.md"), CaptureFixture, Utf8NoBom, CancellationToken.None).ConfigureAwait(false);
    }

    private static async Task<int> SearchTestsAsync(string root, List<string> failures)
    {
        var passed = 0;
        var entries = await RegisterFiles.LoadEntriesAsync(root).ConfigureAwait(false);
        Record(entries.Count is ExpectedEntryCount, "loads five entries", failures, ref passed);

        var alpha = RegisterFiles.Search(entries, ["alpha"]);
        Record(alpha.Count is 1 && Is(alpha[0].Kind, "open"), "search finds open row", failures, ref passed);

        var upper = RegisterFiles.Search(entries, ["ALPHA"]);
        Record(upper.Count is 1, "search ignores case", failures, ref passed);

        var catalog = RegisterFiles.Search(entries, ["shipped", "existing"]);
        Record(catalog.Count is 1 && Is(catalog[0].Kind, "catalog"), "search matches catalog row", failures, ref passed);

        var skipped = RegisterFiles.Search(entries, ["gamma"]);
        Record(skipped.Count is 1 && Is(skipped[0].Kind, "skipped"), "search matches skipped shape", failures, ref passed);

        var ledger = RegisterFiles.Search(entries, ["delta"]);
        Record(ledger.Count is 1 && Is(ledger[0].Kind, "ledger"), "search matches capture ledger", failures, ref passed);

        var none = RegisterFiles.Search(entries, ["nothing-matches"]);
        Record(none.Count is 0, "search returns no match", failures, ref passed);
        return passed;
    }

    private static async Task<int> DuplicateTestsAsync(string root, List<string> failures)
    {
        var passed = 0;
        var entries = await RegisterFiles.LoadEntriesAsync(root).ConfigureAwait(false);
        Record(
            RegisterFiles.FindDuplicates(entries, "idisposable pattern alpha").Count is 1,
            "duplicate exact match",
            failures,
            ref passed);
        Record(
            RegisterFiles.FindDuplicates(entries, "IDisposable pattern alpha with more words").Count is 1,
            "duplicate containment match",
            failures,
            ref passed);
        Record(
            RegisterFiles.FindDuplicates(entries, "A wholly different behavior shape").Count is 0,
            "non-duplicate stays clear",
            failures,
            ref passed);
        return passed;
    }

    private static int ParseTests(string root, List<string> failures)
    {
        var passed = 0;
        string[] required = ["add", "--section", "open", "--pattern", "P", "--source", "S", "--score", "3/5"];
        var withRoot = ToolOptions.TryParse([.. required, "--notes", "N", "--root", root], out _);
        Record(
            withRoot is not null && string.Equals(withRoot.Flags.Root, root, StringComparison.Ordinal),
            "add accepts --root",
            failures,
            ref passed);

        var swallowed = ToolOptions.TryParse([.. required, "--notes", "--dry-run"], out var error);
        Record(
            swallowed is null && error.StartsWith("missing value", StringComparison.Ordinal),
            "a flag is not consumed as an option value",
            failures,
            ref passed);
        return passed;
    }

    private static async Task<int> CommandTestsAsync(string root, List<string> failures)
    {
        var passed = 0;
        var help = await App.RunAsync(["search", "-h", "--extra"]).ConfigureAwait(false);
        Record(help is { ExitCode: 0, Error.Length: 0 } && Is(help.Output, ToolOptions.HelpText + "\n"),
            "help stops parsing and writes usage to stdout", failures, ref passed);

        const int usageError = 2;
        var unknown = await App.RunAsync(["add", "--extra", "--help"]).ConfigureAwait(false);
        Record(unknown is { ExitCode: usageError, Output.Length: 0 }
            && Is(unknown.Error, "unknown flag: --extra\n" + ToolOptions.HelpText + "\n"),
            "an earlier unknown flag writes usage to stderr", failures, ref passed);

        var search = await App.RunAsync(["search", "ALPHA", "--json", "--root", root]).ConfigureAwait(false);
        Record(search is { ExitCode: 0, Error.Length: 0 }
            && search.Output.StartsWith("{\"status\":\"ok\",\"count\":1,", StringComparison.Ordinal)
            && search.Output.Contains("\"pattern\":\"IDisposable pattern alpha\"", StringComparison.Ordinal),
            "search writes JSON for matches at the specified root", failures, ref passed);

        return passed + await DryRunCommandTestsAsync(root, failures).ConfigureAwait(false);
    }

    private static async Task<int> DryRunCommandTestsAsync(string root, List<string> failures)
    {
        var passed = 0;
        var path = Path.Combine(root, RegisterFiles.IndexPath);
        var before = await File.ReadAllTextAsync(path, CancellationToken.None).ConfigureAwait(false);
        string[] args = ["add", "--section", "open", "--pattern", "IDisposable pattern alpha",
            "--source", "test", "--score", "4/5", "--notes", "Notes.", "--dry-run", "--root", root];
        var duplicate = await App.RunAsync(args).ConfigureAwait(false);
        Record(duplicate is { ExitCode: 1, Error.Length: 0 }
            && duplicate.Output.EndsWith("Pass --force to add the row anyway.\n", StringComparison.Ordinal),
            "a duplicate exits with its own status", failures, ref passed);

        var forced = await App.RunAsync([.. args, "--pattern", " IDisposable pattern alpha ", "--force", "--json"]).ConfigureAwait(false);
        var after = await File.ReadAllTextAsync(path, CancellationToken.None).ConfigureAwait(false);
        Record(forced is { ExitCode: 0, Error.Length: 0 }
            && forced.Output.StartsWith("{\"status\":\"would-add\",", StringComparison.Ordinal)
            && Is(before, after), "a forced dry run reports but does not write", failures, ref passed);
        return passed;
    }

    private static async Task<int> TableTestsAsync(string root, List<string> failures)
    {
        var passed = 0;
        var values = new AddValues(
            "open",
            "New candidate omega",
            "review 2026-01-02",
            "4/5",
            "new",
            "Report the shape.",
            string.Empty,
            "design",
            "cs",
            "(none)");
        var outcome = await RegisterWriter.AddTableAsync(root, values, dryRun: false).ConfigureAwait(false);
        Record(Is(outcome.Status, "added"), "table add reports added", failures, ref passed);
        var indexPath = Path.Combine(root, RegisterFiles.IndexPath);
        var indexText = await File.ReadAllTextAsync(indexPath, CancellationToken.None).ConfigureAwait(false);
        Record(indexText.Contains("| New candidate omega | review 2026-01-02 | 4/5 | new | Report the shape. |", StringComparison.Ordinal), "table row written", failures, ref passed);
        Record(!indexText.Contains(OldStamp, StringComparison.Ordinal), "table timestamp bumped", failures, ref passed);
        var openIndex = indexText.IndexOf("New candidate omega", StringComparison.Ordinal);
        var deferredIndex = indexText.IndexOf("## Deferred Candidates", StringComparison.Ordinal);
        Record(openIndex > 0 && openIndex < deferredIndex, "open row before deferred section", failures, ref passed);

        var deferred = new AddValues(
            "deferred",
            "Deferred candidate zeta",
            "review 2026-01-02",
            "2/5",
            "deferred",
            "Needs a site.",
            string.Empty,
            "design",
            "cs",
            "(none)");
        var before = await File.ReadAllTextAsync(indexPath, CancellationToken.None).ConfigureAwait(false);
        var dryOutcome = await RegisterWriter.AddTableAsync(root, deferred, dryRun: true).ConfigureAwait(false);
        var after = await File.ReadAllTextAsync(indexPath, CancellationToken.None).ConfigureAwait(false);
        Record(Is(dryOutcome.Status, "would-add"), "dry run reports would-add", failures, ref passed);
        Record(string.Equals(before, after, StringComparison.Ordinal), "dry run changes nothing", failures, ref passed);

        var deferredOutcome = await RegisterWriter.AddTableAsync(root, deferred, dryRun: false).ConfigureAwait(false);
        var finalText = await File.ReadAllTextAsync(indexPath, CancellationToken.None).ConfigureAwait(false);
        Record(Is(deferredOutcome.Status, "added"), "deferred add reports added", failures, ref passed);
        Record(finalText.Contains("| Deferred candidate zeta |", StringComparison.Ordinal), "deferred row written", failures, ref passed);
        var zetaIndex = finalText.IndexOf("Deferred candidate zeta", StringComparison.Ordinal);
        var finalDeferredIndex = finalText.IndexOf("## Deferred Candidates", StringComparison.Ordinal);
        Record(zetaIndex > finalDeferredIndex, "deferred row after deferred heading", failures, ref passed);
        return passed;
    }

    private static async Task<int> LedgerTestsAsync(string root, List<string> failures)
    {
        var passed = 0;
        var capturePath = Path.Combine(root, RegisterFiles.CapturePath);
        var values = new AddValues(
            "ledger",
            "Brand new observation shape",
            "correction 2026-01-02",
            string.Empty,
            string.Empty,
            string.Empty,
            "Captured before scoring.",
            "design",
            "cs",
            "(none)");
        var outcome = await RegisterWriter.AddLedgerAsync(root, values, dryRun: false).ConfigureAwait(false);
        Record(Is(outcome.Status, "added"), "ledger add reports added", failures, ref passed);
        var text = await File.ReadAllTextAsync(capturePath, CancellationToken.None).ConfigureAwait(false);
        Record(text.Contains("### Captured: Brand new observation shape (1/3): score pending", StringComparison.Ordinal), "ledger heading written", failures, ref passed);
        Record(text.Contains("> **Key**: `brand-new-observation-shape`", StringComparison.Ordinal), "ledger key slug written", failures, ref passed);

        var second = await RegisterWriter.AddLedgerAsync(root, values, dryRun: false).ConfigureAwait(false);
        var updated = await File.ReadAllTextAsync(capturePath, CancellationToken.None).ConfigureAwait(false);
        Record(Is(second.Status, "updated"), "ledger repeat reports updated", failures, ref passed);
        Record(second.Detail.Contains("occurrence 2 of 3", StringComparison.Ordinal), "ledger repeat detail", failures, ref passed);
        Record(updated.Contains("### Captured: Brand new observation shape (2/3): score pending", StringComparison.Ordinal), "ledger heading count bumped", failures, ref passed);
        Record(updated.Contains("occurrence 2 of 3", StringComparison.Ordinal), "ledger source count bumped", failures, ref passed);

        var parenthesized = values with { Pattern = "Prefer Foo() (1/3)" };
        _ = await RegisterWriter.AddLedgerAsync(root, parenthesized, dryRun: false).ConfigureAwait(false);
        _ = await RegisterWriter.AddLedgerAsync(root, parenthesized, dryRun: false).ConfigureAwait(false);
        var promoted = await RegisterWriter.AddLedgerAsync(root, parenthesized, dryRun: false).ConfigureAwait(false);
        var promotedText = await File.ReadAllTextAsync(capturePath, CancellationToken.None).ConfigureAwait(false);
        Record(Is(promoted.Detail, "occurrence 3 of 3"), "parenthesized pattern reaches the promotion threshold", failures, ref passed);
        Record(promotedText.Contains("### Captured: Prefer Foo() (1/3) (3/3): score pending", StringComparison.Ordinal),
            "only the count suffix changes", failures, ref passed);

        var existing = new AddValues(
            "ledger",
            "Ledger pattern delta",
            "correction 2026-01-03",
            string.Empty,
            string.Empty,
            string.Empty,
            "Another observation.",
            "design",
            "cs",
            "(none)");
        var existingOutcome = await RegisterWriter.AddLedgerAsync(root, existing, dryRun: false).ConfigureAwait(false);
        Record(Is(existingOutcome.Status, "updated"), "fixture ledger entry increments", failures, ref passed);
        var existingText = await File.ReadAllTextAsync(capturePath, CancellationToken.None).ConfigureAwait(false);
        Record(existingText.Contains("### Captured: Ledger pattern delta (2/3): score pending", StringComparison.Ordinal), "fixture heading updated", failures, ref passed);
        return passed;
    }

    private static int FormattingTests(List<string> failures)
    {
        var passed = 0;
        Record(
            string.Equals(RegisterWriter.Slugify("Drop an empty PropertyGroup!", MaxSlugLength), "drop-an-empty-propertygroup", StringComparison.Ordinal),
            "slugify punctuation",
            failures,
            ref passed);
        Record(
            string.Equals(RegisterWriter.Slugify("abcdefghijkl", ShortSlugLength), "abcdefghij", StringComparison.Ordinal),
            "slugify truncates",
            failures,
            ref passed);
        Record(
            string.Equals(RegisterFiles.Normalize("  Mixed\tCASE   text "), "mixed case text", StringComparison.Ordinal),
            "normalize whitespace and case",
            failures,
            ref passed);
        return passed;
    }

    private static bool Is(string value, string expected)
    {
        return string.Equals(value, expected, StringComparison.Ordinal);
    }

    private static void Record(bool condition, string name, List<string> failures, ref int passed)
    {
        if (condition)
        {
            passed++;
            return;
        }

        failures.Add(name);
    }
}
