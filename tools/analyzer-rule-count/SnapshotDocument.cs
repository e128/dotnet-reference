using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace E128.Tools;

internal static class SnapshotDocument
{
    internal const string BeginMarker = "<!-- rule-count:begin -->";
    internal const string EndMarker = "<!-- rule-count:end -->";
    private const string RelativePath = "lode/dotnet/analyzers/rule-counts.md";

    internal static async Task WriteAsync(string root, string table, string? timestamp)
    {
        var path = Path.Combine(root, RelativePath);
        var lines = await File.ReadAllLinesAsync(path, CancellationToken.None).ConfigureAwait(false);
        var output = Rebuild(lines, table, timestamp);
        await File.WriteAllTextAsync(path, output, new UTF8Encoding(false), CancellationToken.None)
            .ConfigureAwait(false);
    }

    internal static async Task<bool> IsCurrentAsync(string root, string table)
    {
        var path = Path.Combine(root, RelativePath);
        string[] lines;
        try
        {
            lines = await File.ReadAllLinesAsync(path, CancellationToken.None).ConfigureAwait(false);
        }
        catch (FileNotFoundException)
        {
            return false;
        }

        return string.Equals(ExtractBlock(lines), Normalize(table), StringComparison.Ordinal);
    }

    private static string Rebuild(string[] lines, string table, string? timestamp)
    {
        var builder = new StringBuilder();
        var skipping = false;
        var wroteBlock = false;

        foreach (var line in lines)
        {
            var trimmed = line.Trim();

            if (timestamp is not null && trimmed.StartsWith("*Updated:", StringComparison.Ordinal))
            {
                builder.Append("*Updated: ").Append(timestamp).Append("*\n");
                continue;
            }

            if (string.Equals(trimmed, BeginMarker, StringComparison.Ordinal))
            {
                builder.Append(BeginMarker).Append('\n').Append(Normalize(table)).Append('\n');
                skipping = true;
                wroteBlock = true;
                continue;
            }

            if (string.Equals(trimmed, EndMarker, StringComparison.Ordinal))
            {
                skipping = false;
                builder.Append(EndMarker).Append('\n');
                continue;
            }

            if (!skipping)
            {
                builder.Append(line).Append('\n');
            }
        }

        if (!wroteBlock)
        {
            throw new InvalidOperationException($"Snapshot markers are missing from {RelativePath}");
        }

        return builder.ToString();
    }

    private static string ExtractBlock(string[] lines)
    {
        var builder = new StringBuilder();
        var inside = false;
        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (string.Equals(trimmed, BeginMarker, StringComparison.Ordinal))
            {
                inside = true;
                continue;
            }

            if (string.Equals(trimmed, EndMarker, StringComparison.Ordinal))
            {
                break;
            }

            if (inside)
            {
                builder.Append(line).Append('\n');
            }
        }

        return Normalize(builder.ToString());
    }

    private static string Normalize(string text)
    {
        return text.Replace("\r\n", "\n", StringComparison.Ordinal).Trim();
    }
}
