using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CandidateRegister;

internal static class RegisterFiles
{
    internal const string IndexPath = "lode/dotnet/analyzer-candidates/index.md";
    internal const string CatalogPath = "lode/dotnet/analyzer-candidates/catalog.md";
    internal const string SkippedPath = "lode/dotnet/analyzer-candidates/skipped-decisions.md";
    internal const string CapturePath = "lode/dotnet/analyzer-candidates/capture-ledger.md";

    private const int MinimumDuplicateLength = 12;
    private const int PatternColumn = 0;
    private const int StatusColumn = 3;
    private const int CatalogNameColumn = 1;
    private const int CatalogStatusColumn = 2;
    private const int MinimumCells = 5;

    internal static string? FindRoot(string? explicitRoot)
    {
        if (explicitRoot is { Length: > 0 })
        {
            var fullPath = Path.GetFullPath(explicitRoot);
            return Directory.Exists(fullPath) ? fullPath : null;
        }

        var directory = Directory.GetCurrentDirectory();
        while (directory.Length > 0)
        {
            if (File.Exists(Path.Combine(directory, IndexPath)))
            {
                return directory;
            }

            var parent = Directory.GetParent(directory)?.FullName;
            if (parent is null || string.Equals(parent, directory, StringComparison.Ordinal))
            {
                return null;
            }

            directory = parent;
        }

        return null;
    }

    internal static async Task<List<RegisterEntry>> LoadEntriesAsync(string root)
    {
        var entries = new List<RegisterEntry>();
        var indexLines = await ReadLinesAsync(Path.Combine(root, IndexPath)).ConfigureAwait(false);
        CollectIndex(indexLines, entries);
        CollectCaptured(indexLines, IndexPath, "captured", entries);
        CollectCatalog(await ReadLinesAsync(Path.Combine(root, CatalogPath)).ConfigureAwait(false), entries);
        CollectSkipped(await ReadLinesAsync(Path.Combine(root, SkippedPath)).ConfigureAwait(false), entries);
        CollectCaptured(await ReadLinesAsync(Path.Combine(root, CapturePath)).ConfigureAwait(false), CapturePath, "ledger", entries);
        return entries;
    }

    internal static IReadOnlyList<RegisterEntry> Search(IEnumerable<RegisterEntry> entries, ImmutableArray<string> terms)
    {
        var matches = new List<RegisterEntry>();
        foreach (var entry in entries)
        {
            if (Matches(entry, terms))
            {
                matches.Add(entry);
            }
        }

        return matches;
    }

    internal static IReadOnlyList<RegisterEntry> FindDuplicates(IEnumerable<RegisterEntry> entries, string pattern)
    {
        var candidate = Normalize(pattern);
        var matches = new List<RegisterEntry>();
        foreach (var entry in entries)
        {
            var existing = Normalize(entry.Pattern);
            if (existing.Length > 0 && IsSameShape(candidate, existing))
            {
                matches.Add(entry);
            }
        }

        return matches;
    }

    internal static string Normalize(string text)
    {
        var builder = new StringBuilder(text.Length);
        var pendingSpace = false;
        foreach (var character in text)
        {
            if (char.IsWhiteSpace(character))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (pendingSpace)
            {
                _ = builder.Append(' ');
                pendingSpace = false;
            }

            _ = builder.Append(char.ToLowerInvariant(character));
        }

        return builder.ToString();
    }

    internal static bool IsSameShape(string candidate, string existing)
    {
        if (string.Equals(candidate, existing, StringComparison.Ordinal))
        {
            return true;
        }

        if (Math.Min(candidate.Length, existing.Length) < MinimumDuplicateLength)
        {
            return false;
        }

        return existing.Contains(candidate, StringComparison.Ordinal)
            || candidate.Contains(existing, StringComparison.Ordinal);
    }

    private static async Task<string[]> ReadLinesAsync(string path)
    {
        try
        {
            return await File.ReadAllLinesAsync(path, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return [];
        }
    }

    private static bool Matches(RegisterEntry entry, ImmutableArray<string> terms)
    {
        var haystack = entry.Pattern + "\n" + entry.Raw;
        foreach (var term in terms)
        {
            if (!haystack.Contains(term, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    private static void CollectIndex(string[] lines, List<RegisterEntry> entries)
    {
        var kind = string.Empty;
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                kind = IndexSectionKind(line);
                continue;
            }

            if (line.StartsWith("### ", StringComparison.Ordinal))
            {
                kind = string.Empty;
                continue;
            }

            if (kind.Length > 0)
            {
                TryAddIndexRow(line, index, kind, entries);
            }
        }
    }

    private static string IndexSectionKind(string line)
    {
        if (line.Contains("Candidates for Consideration", StringComparison.Ordinal))
        {
            return "open";
        }

        return line.Contains("Deferred Candidates", StringComparison.Ordinal) ? "deferred" : string.Empty;
    }

    private static void TryAddIndexRow(string line, int index, string kind, List<RegisterEntry> entries)
    {
        if (!line.StartsWith("| ", StringComparison.Ordinal) || IsTableHeaderOrRule(line))
        {
            return;
        }

        var cells = SplitCells(line);
        if (cells.Length < MinimumCells)
        {
            return;
        }

        entries.Add(new RegisterEntry(IndexPath, index + 1, kind, cells[StatusColumn], cells[PatternColumn], line));
    }

    private static void CollectCatalog(string[] lines, List<RegisterEntry> entries)
    {
        var inCatalog = false;
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                inCatalog = string.Equals(line.Trim(), "## Catalog", StringComparison.Ordinal);
                continue;
            }

            if (!inCatalog || !line.StartsWith("| ", StringComparison.Ordinal) || IsTableHeaderOrRule(line))
            {
                continue;
            }

            var cells = SplitCells(line);
            if (cells.Length >= MinimumCells)
            {
                entries.Add(new RegisterEntry(CatalogPath, index + 1, "catalog", cells[CatalogStatusColumn], cells[CatalogNameColumn], line));
            }
        }
    }

    private static void CollectSkipped(string[] lines, List<RegisterEntry> entries)
    {
        string? heading = null;
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                heading = line["## ".Length..].Trim();
                continue;
            }

            if (heading is not null && line.StartsWith("**Pattern**: ", StringComparison.Ordinal))
            {
                entries.Add(new RegisterEntry(
                    SkippedPath,
                    index + 1,
                    "skipped",
                    "declined",
                    line["**Pattern**: ".Length..].Trim(),
                    heading + " " + line));
                heading = null;
            }
        }
    }

    private static void CollectCaptured(string[] lines, string relativePath, string kind, List<RegisterEntry> entries)
    {
        string? capturedHeading = null;
        var capturedLine = 0;
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
            if (line.StartsWith("### Captured: ", StringComparison.Ordinal))
            {
                capturedHeading = line["### Captured: ".Length..].Trim();
                capturedLine = index + 1;
                continue;
            }

            if (line.StartsWith("### ", StringComparison.Ordinal) || line.StartsWith("## ", StringComparison.Ordinal))
            {
                capturedHeading = null;
                continue;
            }

            if (capturedHeading is not null && line.StartsWith("> **Pattern**: ", StringComparison.Ordinal))
            {
                entries.Add(new RegisterEntry(
                    relativePath,
                    capturedLine,
                    kind,
                    "captured",
                    line["> **Pattern**: ".Length..].Trim(),
                    capturedHeading + " " + line));
                capturedHeading = null;
            }
        }
    }

    private static bool IsTableHeaderOrRule(string line)
    {
        var trimmed = line.Trim();
        if (trimmed.StartsWith("| Pattern", StringComparison.Ordinal)
            || trimmed.StartsWith("| ID", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var cell in SplitCells(trimmed))
        {
            if (cell.Length is 0 || cell.Trim('-').Length > 0)
            {
                return false;
            }
        }

        return true;
    }

    private static string[] SplitCells(string line)
    {
        var trimmed = line.Trim();
        if (trimmed.Length > 0 && trimmed[0] == '|')
        {
            trimmed = trimmed[1..];
        }

        if (trimmed.Length > 0 && trimmed[^1] == '|')
        {
            trimmed = trimmed[..^1];
        }

        var parts = trimmed.Split('|');
        for (var index = 0; index < parts.Length; index++)
        {
            parts[index] = parts[index].Trim();
        }

        return parts;
    }
}
