using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace PrBody;

internal static class PrBodyRenderer
{
    internal static string RenderMarkdown(PrBodyData data)
    {
        var builder = new StringBuilder();
        AppendSection(builder, "## Executive Summary", "<!-- Describe the change and why it matters. -->");
        AppendSection(builder, "## Code Changes", string.Empty);
        AppendFiles(builder, data.Files);
        AppendTests(builder, data.Gates);
        AppendSection(builder, "## Review Guide", "<!-- Point the reviewer at the risky part. -->");
        AppendSection(builder, "## Rollback", "<!-- State the revert or restore step. -->");
        AppendSection(builder, "## Links", "<!-- Add the issue, decision, or upstream reference. -->");
        return builder.ToString();
    }

    internal static string RenderJson(PrBodyData data)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("branch", data.Branch);
            writer.WriteString("base", data.Base);
            writer.WriteStartArray("commits");
            foreach (var commit in data.Commits)
            {
                writer.WriteStartObject();
                writer.WriteString("short", commit.Short);
                writer.WriteString("subject", commit.Subject);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteStartArray("files");
            foreach (var file in data.Files)
            {
                writer.WriteStartObject();
                writer.WriteString("path", file.Location);
                writer.WriteString("group", file.Group);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteStartArray("gates");
            foreach (var gate in data.Gates)
            {
                writer.WriteStringValue(gate);
            }

            writer.WriteEndArray();
            writer.WriteString("markdown", RenderMarkdown(data));
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void AppendSection(StringBuilder builder, string heading, string body)
    {
        _ = builder.AppendLine(heading).AppendLine();
        if (string.IsNullOrEmpty(body))
        {
            return;
        }

        _ = builder.AppendLine(body).AppendLine();
    }

    private static void AppendFiles(StringBuilder builder, ImmutableArray<ChangedFile> files)
    {
        if (files.IsEmpty)
        {
            _ = builder.AppendLine("No files recorded.").AppendLine();
            return;
        }

        var ordered = files
            .OrderBy(static file => FileGroups.Rank(file.Group))
            .ThenBy(static file => file.Location, StringComparer.Ordinal);
        var currentGroup = string.Empty;
        foreach (var file in ordered)
        {
            if (!string.Equals(file.Group, currentGroup, StringComparison.Ordinal))
            {
                if (!string.IsNullOrEmpty(currentGroup))
                {
                    _ = builder.AppendLine();
                }

                currentGroup = file.Group;
                _ = builder.AppendLine($"### {currentGroup}").AppendLine();
            }

            _ = builder.AppendLine($"- `{file.Location}`");
        }

        _ = builder.AppendLine();
    }

    private static void AppendTests(StringBuilder builder, ImmutableArray<string> gates)
    {
        _ = builder.AppendLine("## Tests and Tooling")
            .AppendLine()
            .AppendLine(gates.IsEmpty
                ? "Gates: not available."
                : $"Gates: {string.Join(", ", gates)}")
            .AppendLine()
            .AppendLine("Revision: <!-- state the commit and the test scope. -->")
            .AppendLine("Test results: <!-- state the command and the counts. Write \"not run\" and the reason for a skipped check. -->")
            .AppendLine();
    }
}
