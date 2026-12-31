using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace CandidateRegister;

internal static class RegisterWriter
{
    private const int MaxSlugLength = 60;
    private const int MaxOccurrence = 3;
    private const int FirstSuffix = 2;
    private const int LinesAfterPendingHeading = 2;

    internal static TimeProvider TimeProvider { get; set; } = TimeProvider.System;

    internal static string NowTimestamp()
    {
        return TimeProvider.GetUtcNow().UtcDateTime.ToString("s", CultureInfo.InvariantCulture) + "Z";
    }

    internal static string Slugify(string text, int maxLength)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var character in text)
        {
            if (char.IsAsciiLetterOrDigit(character))
            {
                _ = builder.Append(char.ToLowerInvariant(character));
                continue;
            }

            if (builder.Length > 0 && builder[^1] != '-')
            {
                _ = builder.Append('-');
            }
        }

        if (builder.Length > maxLength)
        {
            builder.Length = maxLength;
        }

        var end = builder.Length;
        for (var index = builder.Length - 1; index >= 0 && builder[index] == '-'; index--)
        {
            end = index;
        }

        builder.Length = end;
        return builder.Length > 0 ? builder.ToString() : "captured";
    }

    internal static async Task<AddOutcome> AddTableAsync(string root, AddValues values, bool dryRun)
    {
        var path = Path.Combine(root, RegisterFiles.IndexPath);
        if (!File.Exists(path))
        {
            return Missing("index.md", values);
        }

        var file = await TextFile.ReadAsync(path).ConfigureAwait(false);
        var heading = string.Equals(values.Section, "open", StringComparison.Ordinal)
            ? "## Candidates for Consideration"
            : "## Deferred Candidates";
        var headingIndex = file.FindRow(heading);
        var headerIndex = file.FindHeader(headingIndex);
        if (headingIndex < 0 || headerIndex < 0)
        {
            return new AddOutcome(
                "invalid",
                RegisterFiles.IndexPath,
                0,
                values.Section,
                values.Pattern,
                $"missing section or table: {heading}");
        }

        var insertAt = file.TableEnd(headerIndex);
        file.InsertLine(insertAt, $"| {values.Pattern} | {values.Source} | {values.Score} | {values.Status} | {values.Notes} |");
        file.Stamp();
        if (!dryRun)
        {
            await file.WriteAsync(path).ConfigureAwait(false);
        }

        return new AddOutcome(
            dryRun ? "would-add" : "added",
            RegisterFiles.IndexPath,
            insertAt + 1,
            values.Section,
            values.Pattern,
            string.Empty);
    }

    internal static async Task<AddOutcome> AddLedgerAsync(string root, AddValues values, bool dryRun)
    {
        var path = Path.Combine(root, RegisterFiles.IndexPath);
        if (!File.Exists(path))
        {
            return Missing("index.md", values);
        }

        var file = await TextFile.ReadAsync(path).ConfigureAwait(false);
        var existing = FindLedgerBlock(file.Lines, values.Pattern);
        return existing is not null
            ? await IncrementLedgerAsync(file, path, existing, values, dryRun).ConfigureAwait(false)
            : await AppendLedgerAsync(file, path, values, dryRun).ConfigureAwait(false);
    }

    private static async Task<AddOutcome> IncrementLedgerAsync(
        TextFile file,
        string path,
        LedgerBlock existing,
        AddValues values,
        bool dryRun)
    {
        var newCount = Math.Min(MaxOccurrence, existing.Count + 1);
        var countText = existing.Count.ToString(CultureInfo.InvariantCulture);
        var newCountText = newCount.ToString(CultureInfo.InvariantCulture);
        var heading = file.Lines[existing.HeadingIndex];
        var marker = $"({countText}/3):";
        var markerIndex = heading.LastIndexOf(marker, StringComparison.Ordinal);
        if (markerIndex >= 0)
        {
            file.SetLine(existing.HeadingIndex, heading[..markerIndex] + $"({newCountText}/3):" + heading[(markerIndex + marker.Length)..]);
        }
        if (existing.SourceIndex >= 0)
        {
            file.SetLine(
                existing.SourceIndex,
                file.Lines[existing.SourceIndex].Replace($"occurrence {countText} of 3", $"occurrence {newCountText} of 3", StringComparison.Ordinal));
        }

        file.Stamp();
        if (!dryRun)
        {
            await file.WriteAsync(path).ConfigureAwait(false);
        }

        return new AddOutcome(
            dryRun ? "would-update" : "updated",
            RegisterFiles.IndexPath,
            existing.HeadingIndex + 1,
            "ledger",
            values.Pattern,
            $"occurrence {newCountText} of {MaxOccurrence.ToString(CultureInfo.InvariantCulture)}");
    }

    private static async Task<AddOutcome> AppendLedgerAsync(
        TextFile file,
        string path,
        AddValues values,
        bool dryRun)
    {
        var maxText = MaxOccurrence.ToString(CultureInfo.InvariantCulture);
        var key = UniqueKey(file.Lines, Slugify(values.Pattern, MaxSlugLength));
        var block = new List<string>
        {
            $"### Captured: {values.Pattern} (1/{maxText}): score pending",
            $"> **Key**: `{key}`",
            $"> **Class**: `{values.ClassName}`, **Lang**: `{values.Lang}`, **File**: `{values.File}`",
            $"> **Pattern**: {values.Pattern}",
            $"> **Why**: {values.Why}",
            $"> **Source**: `{values.Source}`, occurrence 1 of {maxText}",
        };
        var pendingHeading = EnsurePendingSection(file);
        var headingIndex = InsertPendingBlock(file, pendingHeading, block);
        file.Stamp();
        if (!dryRun)
        {
            await file.WriteAsync(path).ConfigureAwait(false);
        }

        return new AddOutcome(
            dryRun ? "would-add" : "added",
            RegisterFiles.IndexPath,
            headingIndex + 1,
            "ledger",
            values.Pattern,
            $"occurrence 1 of {maxText}");
    }

    private static int EnsurePendingSection(TextFile file)
    {
        var heading = file.FindRow(RegisterFiles.PendingHeading);
        if (heading >= 0)
        {
            return heading;
        }

        file.TrimTrailingBlank();
        if (file.Lines.Count > 0)
        {
            file.AddLine(string.Empty);
        }

        file.AddLine(RegisterFiles.PendingHeading);
        file.AddLine(string.Empty);
        return file.Lines.Count - LinesAfterPendingHeading;
    }

    private static int InsertPendingBlock(TextFile file, int headingIndex, List<string> block)
    {
        var insertAt = file.SectionEnd(headingIndex);
        while (insertAt > headingIndex + 1 && file.Lines[insertAt - 1].Length is 0)
        {
            insertAt--;
        }

        var lines = new List<string>(block.Count + 1) { string.Empty };
        lines.AddRange(block);
        file.InsertLines(insertAt, lines);
        return insertAt + 1;
    }

    private static AddOutcome Missing(string file, AddValues values)
    {
        return new AddOutcome("missing", file, 0, values.Section, values.Pattern, $"file not found: {file}");
    }

    private static LedgerBlock? FindLedgerBlock(IReadOnlyList<string> lines, string pattern)
    {
        var candidate = RegisterFiles.Normalize(pattern);
        for (var index = 0; index < lines.Count; index++)
        {
            if (!lines[index].StartsWith("### Captured: ", StringComparison.Ordinal))
            {
                continue;
            }

            var end = FindBlockEnd(lines, index + 1);
            var patternIndex = FindLinePrefix(lines, index + 1, end, "> **Pattern**: ");
            if (patternIndex < 0)
            {
                continue;
            }

            var existing = RegisterFiles.Normalize(lines[patternIndex]["> **Pattern**: ".Length..]);
            if (RegisterFiles.IsSameShape(candidate, existing))
            {
                var count = ParseCount(lines[index]);
                var sourceIndex = FindLinePrefix(lines, patternIndex + 1, end, "> **Source**: ");
                return new LedgerBlock(index, sourceIndex, count);
            }
        }

        return null;
    }

    private static int FindBlockEnd(IReadOnlyList<string> lines, int start)
    {
        for (var index = start; index < lines.Count; index++)
        {
            var line = lines[index];
            if (line.StartsWith("### ", StringComparison.Ordinal) || line.StartsWith("## ", StringComparison.Ordinal))
            {
                return index;
            }
        }

        return lines.Count;
    }

    private static int FindLinePrefix(IReadOnlyList<string> lines, int start, int end, string prefix)
    {
        for (var index = start; index < end; index++)
        {
            if (lines[index].StartsWith(prefix, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    private static int ParseCount(string heading)
    {
        var close = heading.LastIndexOf("/3):", StringComparison.Ordinal);
        var open = close < 0 ? -1 : heading.AsSpan(0, close).LastIndexOf('(');
        if (open < 0 || close < 0 || close <= open + 1)
        {
            return 1;
        }

        var start = open + 1;
        var length = close - start;
        if (length <= 0)
        {
            return 1;
        }

        var text = heading.AsSpan(start, length);
        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var count)
            && count is >= 1 and <= MaxOccurrence
            ? count
            : 1;
    }

    private static string UniqueKey(IReadOnlyList<string> lines, string baseKey)
    {
        var keyList = new List<string>(lines.Count);
        foreach (var line in lines)
        {
            if (line.StartsWith("> **Key**: ", StringComparison.Ordinal))
            {
                keyList.Add(line["> **Key**: ".Length..].Trim().Trim('`'));
            }
        }

        HashSet<string> keys = [with(StringComparer.Ordinal), .. keyList];
        if (!keys.Contains(baseKey))
        {
            return baseKey;
        }

        var limit = keys.Count + FirstSuffix;
        for (var suffix = FirstSuffix; suffix <= limit; suffix++)
        {
            var candidate = $"{baseKey}-{suffix.ToString(CultureInfo.InvariantCulture)}";
            if (!keys.Contains(candidate))
            {
                return candidate;
            }
        }

        return $"{baseKey}-{limit.ToString(CultureInfo.InvariantCulture)}";
    }
}
