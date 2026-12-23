using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CloneScan;

/// <summary>
///     Compares the clone groups of <c lang="text">src/</c> and <c lang="text">tests/</c> with the
///     committed baseline. The baseline holds one line per accepted group: the hash and the member
///     count. A new group, or a group with more members than its line, fails the check. The update
///     mode only removes or lowers lines, so the baseline never grows after the first write.
/// </summary>
internal static class CloneBaseline
{
    private const string BaselinePath = "tools/clone-scan/baseline.txt";
    private const int Failure = 1;
    private const int MinimumGroupSize = 2;
    private const string Header = "# clone-scan baseline: accepted clone groups as \"hash members\". scripts/clone-scan.sh --update only shrinks it.";

    private static readonly ImmutableArray<string> ScannedRoots = ["src", "tests"];

    internal static async Task<CloneReport> RunAsync(string mode, string root, CancellationToken cancellationToken)
    {
        var groups = Group(await ScanAsync(root, cancellationToken).ConfigureAwait(false));
        var baselineFile = Path.Combine(root, BaselinePath);
        var exists = File.Exists(baselineFile);
        var baseline = exists
            ? await ReadAsync(baselineFile, cancellationToken).ConfigureAwait(false)
            : ImmutableSortedDictionary<string, int>.Empty;

        if (string.Equals(mode, "--list", StringComparison.Ordinal))
        {
            return new CloneReport(0, Render(groups.Values), string.Empty);
        }

        if (string.Equals(mode, "--init", StringComparison.Ordinal))
        {
            if (exists)
            {
                return new CloneReport(Failure, string.Empty, "clone-scan: a baseline exists. Use --update, which only shrinks it.\n");
            }

            var all = groups.ToImmutableSortedDictionary(static pair => pair.Key, static pair => pair.Value.Length, StringComparer.Ordinal);
            await WriteAsync(baselineFile, all, cancellationToken).ConfigureAwait(false);
            return new CloneReport(0, Invariant($"clone-scan: wrote {all.Count} accepted groups.\n"), string.Empty);
        }

        if (string.Equals(mode, "--update", StringComparison.Ordinal))
        {
            baseline = Shrink(baseline, groups);
            await WriteAsync(baselineFile, baseline, cancellationToken).ConfigureAwait(false);
        }

        return Check(groups, baseline);
    }

    internal static ImmutableSortedDictionary<string, ImmutableArray<CloneMember>> Group(IEnumerable<CloneMember> members)
    {
        return members
            .GroupBy(static member => member.Hash, StringComparer.Ordinal)
            .Where(static group => group.Skip(MinimumGroupSize - 1).Any())
            .ToImmutableSortedDictionary(
                static group => group.Key,
                static group => group.OrderBy(static member => member.Location, StringComparer.Ordinal).ToImmutableArray(),
                StringComparer.Ordinal);
    }

    internal static ImmutableArray<ImmutableArray<CloneMember>> NewClones(
        IReadOnlyDictionary<string, ImmutableArray<CloneMember>> groups,
        IReadOnlyDictionary<string, int> baseline)
    {
        return
        [
            .. groups
                .Where(pair => !baseline.TryGetValue(pair.Key, out var accepted) || pair.Value.Length > accepted)
                .Select(static pair => pair.Value)
        ];
    }

    private static CloneReport Check(
        ImmutableSortedDictionary<string, ImmutableArray<CloneMember>> groups,
        ImmutableSortedDictionary<string, int> baseline)
    {
        var fresh = NewClones(groups, baseline);
        return fresh.Length is 0
            ? new CloneReport(0, Invariant($"clone-scan: ok, {groups.Count} groups, all in the baseline.\n"), string.Empty)
            : new CloneReport(
                Failure,
                string.Empty,
                "clone-scan: a method body repeats under a rename. Call one shared helper instead of a copy:\n" + Render(fresh));
    }

    private static ImmutableSortedDictionary<string, int> Shrink(
        ImmutableSortedDictionary<string, int> baseline,
        ImmutableSortedDictionary<string, ImmutableArray<CloneMember>> groups)
    {
        return baseline
            .Where(pair => groups.ContainsKey(pair.Key))
            .ToImmutableSortedDictionary(
                static pair => pair.Key,
                pair => Math.Min(pair.Value, groups[pair.Key].Length),
                StringComparer.Ordinal);
    }

    private static async Task<List<CloneMember>> ScanAsync(string root, CancellationToken cancellationToken)
    {
        var files = await Task.Run(() => SourceFiles(root), cancellationToken).ConfigureAwait(false);
        var members = new List<CloneMember>(capacity: files.Length);
        foreach (var relative in files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var text = await File.ReadAllTextAsync(Path.Combine(root, relative), cancellationToken).ConfigureAwait(false);
            members.AddRange(CloneScanner.Scan(relative, text, cancellationToken));
        }

        return members;
    }

    private static string[] SourceFiles(string root)
    {
        return
        [
            .. ScannedRoots
                .SelectMany(scanned => Directory.EnumerateFiles(Path.Combine(root, scanned), "*.cs", SearchOption.AllDirectories))
                .Select(file => Path.GetRelativePath(root, file).Replace('\\', '/'))
                .Where(static relative => !relative.Contains("/obj/", StringComparison.Ordinal)
                                          && !relative.Contains("/bin/", StringComparison.Ordinal))
                .Order(StringComparer.Ordinal)
        ];
    }

    private static async Task<ImmutableSortedDictionary<string, int>> ReadAsync(string path, CancellationToken cancellationToken)
    {
        var builder = ImmutableSortedDictionary.CreateBuilder<string, int>(StringComparer.Ordinal);
        foreach (var line in await File.ReadAllLinesAsync(path, cancellationToken).ConfigureAwait(false))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length is MinimumGroupSize
                && line[0] is not '#'
                && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var count))
            {
                builder[parts[0]] = count;
            }
        }

        return builder.ToImmutable();
    }

    private static Task WriteAsync(string path, ImmutableSortedDictionary<string, int> baseline, CancellationToken cancellationToken)
    {
        var lines = baseline
            .Select(static pair => Invariant($"{pair.Key} {pair.Value}"))
            .Prepend(Header);
        return File.WriteAllLinesAsync(path, lines, cancellationToken);
    }

    private static string Render(IEnumerable<ImmutableArray<CloneMember>> groups)
    {
        var builder = new StringBuilder();
        foreach (var group in groups)
        {
            _ = builder.Append(group[0].Hash).Append(":\n");
            foreach (var member in group)
            {
                _ = builder.Append("  ").Append(member.Location).Append('\n');
            }
        }

        return builder.ToString();
    }

    private static string Invariant(FormattableString text)
    {
        return FormattableString.Invariant(text);
    }
}
