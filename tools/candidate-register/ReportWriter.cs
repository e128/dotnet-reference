using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;

namespace CandidateRegister;

internal static class ReportWriter
{
    private const int CapacityPerMatch = 64;

    internal static string RenderMatches(string status, IReadOnlyList<RegisterEntry> matches, bool json)
    {
        if (json)
        {
            return RenderMatchesJson(status, matches);
        }

        if (matches.Count is 0)
        {
            return "No matches.\n";
        }

        var builder = new StringBuilder(matches.Count * CapacityPerMatch);
        foreach (var match in matches)
        {
            _ = builder.Append(match.File)
                .Append(':')
                .Append(match.Line.ToString(CultureInfo.InvariantCulture))
                .Append(" [")
                .Append(match.Kind)
                .Append('/')
                .Append(match.Status)
                .Append("] ")
                .AppendLine(match.Pattern);
        }

        return builder.ToString();
    }

    internal static string RenderAdd(AddOutcome outcome, bool json)
    {
        if (json)
        {
            return RenderAddJson(outcome);
        }

        var location = $"{outcome.File}:{outcome.Line.ToString(CultureInfo.InvariantCulture)}";
        var detail = outcome.Detail.Length > 0 ? $" ({outcome.Detail})" : string.Empty;
        return outcome.Status switch
        {
            "added" => $"Added {outcome.Section} row at {location}{detail}\n",
            "would-add" => $"Dry run: would add {outcome.Section} row at {location}{detail}\n",
            "updated" => $"Updated {outcome.Section} row at {location}{detail}\n",
            "would-update" => $"Dry run: would update {outcome.Section} row at {location}{detail}\n",
            _ => $"{outcome.Status}: {location}{detail}\n",
        };
    }

    private static string RenderMatchesJson(string status, IReadOnlyList<RegisterEntry> matches)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("status", status);
            writer.WriteNumber("count", matches.Count);
            writer.WriteStartArray("matches");
            foreach (var match in matches)
            {
                writer.WriteStartObject();
                writer.WriteString("file", match.File);
                writer.WriteNumber("line", match.Line);
                writer.WriteString("kind", match.Kind);
                writer.WriteString("status", match.Status);
                writer.WriteString("pattern", match.Pattern);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    private static string RenderAddJson(AddOutcome outcome)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("status", outcome.Status);
            writer.WriteString("file", outcome.File);
            writer.WriteNumber("line", outcome.Line);
            writer.WriteString("section", outcome.Section);
            writer.WriteString("pattern", outcome.Pattern);
            writer.WriteString("detail", outcome.Detail);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }
}
