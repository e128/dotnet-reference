using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace E128.Tools;

internal static class ReportRenderer
{
    private const int NumericColumnStart = 2;

    private static readonly ImmutableArray<string> Headers =
        ["Package", "Version", "Rules", "At error", "Blanket", "Promoted", "Below error"];

    internal static string RenderMarkdown(IReadOnlyList<PackageRuleCount> counts)
    {
        var rows = new List<string[]>(counts.Count + 1);
        var totalRules = 0;
        var totalAtError = 0;
        var totalBlanket = 0;
        var totalPromoted = 0;
        var totalBelow = 0;

        foreach (var count in counts)
        {
            rows.Add(Row(count));
            totalRules += count.Total;
            totalAtError += count.AtError;
            totalBlanket += count.DefaultOnAtError;
            totalPromoted += count.Promoted;
            totalBelow += count.BelowError;
        }

        rows.Add(
        [
            "**Total**",
            string.Empty,
            Format(totalRules),
            Format(totalAtError),
            Format(totalBlanket),
            Format(totalPromoted),
            Format(totalBelow),
        ]);

        var widths = ColumnWidths(rows);
        var builder = new StringBuilder();
        AppendRow(builder, Headers, widths);
        AppendSeparator(builder, widths);
        foreach (var row in CollectionsMarshal.AsSpan(rows))
        {
            AppendRow(builder, row, widths);
        }

        return builder.ToString().TrimEnd('\n');
    }

    internal static string RenderJson(IReadOnlyList<PackageRuleCount> counts)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartArray();
            foreach (var count in counts)
            {
                writer.WriteStartObject();
                writer.WriteString("package", count.PackageId);
                writer.WriteString("version", count.Version);
                writer.WriteNumber("rules", count.Total);
                writer.WriteNumber("atError", count.AtError);
                writer.WriteNumber("blanket", count.DefaultOnAtError);
                writer.WriteNumber("promoted", count.Promoted);
                writer.WriteNumber("belowError", count.BelowError);
                writer.WriteStartArray("below");
                foreach (var rule in count.BelowRules)
                {
                    writer.WriteStringValue(rule);
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static string[] Row(PackageRuleCount count)
    {
        return
        [
            count.PackageId,
            count.Version,
            Format(count.Total),
            Format(count.AtError),
            Format(count.DefaultOnAtError),
            Format(count.Promoted),
            Format(count.BelowError),
        ];
    }

    private static string Format(int value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    private static List<int> ColumnWidths(List<string[]> rows)
    {
        var widths = new List<int>(Headers.Length);
        foreach (var header in Headers)
        {
            widths.Add(header.Length);
        }

        foreach (var row in CollectionsMarshal.AsSpan(rows))
        {
            var column = 0;
            foreach (var cell in row)
            {
                widths[column] = Math.Max(widths[column], cell.Length);
                column++;
            }
        }

        return widths;
    }

    private static void AppendRow(StringBuilder builder, IReadOnlyList<string> cells, List<int> widths)
    {
        builder.Append("| ");
        var column = 0;
        foreach (var cell in cells)
        {
            if (column > 0)
            {
                builder.Append(" | ");
            }

            var width = widths[column];
            builder.Append(column < NumericColumnStart ? cell.PadRight(width) : cell.PadLeft(width));
            column++;
        }

        builder.Append(" |\n");
    }

    private static void AppendSeparator(StringBuilder builder, List<int> widths)
    {
        builder.Append("| ");
        for (var column = 0; column < widths.Count; column++)
        {
            if (column > 0)
            {
                builder.Append(" | ");
            }

            builder.Append(column < NumericColumnStart
                ? new string('-', widths[column])
                : new string('-', widths[column] - 1) + ":");
        }

        builder.Append(" |\n");
    }
}
