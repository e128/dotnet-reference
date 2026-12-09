using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;

namespace PackageAlign;

internal static class ReportRenderer
{
    internal static string Render(IReadOnlyList<FileReport> reports, ToolOptions options) =>
        options.Json ? RenderJson(reports, options) : RenderText(reports, options);

    private static string RenderText(IReadOnlyList<FileReport> reports, ToolOptions options)
    {
        var builder = new StringBuilder();
        if (string.Equals(options.Command, "fix", StringComparison.Ordinal))
        {
            AppendFix(builder, reports, options);
        }
        else
        {
            AppendCheck(builder, reports);
        }

        return builder.ToString();
    }

    private static void AppendCheck(StringBuilder builder, IReadOnlyList<FileReport> reports)
    {
        var findingCount = 0;
        var fileCount = 0;

        foreach (var report in reports)
        {
            if (report.Findings.IsEmpty)
            {
                continue;
            }

            fileCount++;
            findingCount += report.Findings.Length;
            builder.AppendLine(DisplayPath(report.File));
            AppendFindings(builder, report.Findings);
        }

        builder.AppendLine(findingCount is 0
            ? $"No version drift in {reports.Count.ToString(CultureInfo.InvariantCulture)} file(s)."
            : $"{findingCount.ToString(CultureInfo.InvariantCulture)} finding(s) in {fileCount.ToString(CultureInfo.InvariantCulture)} file(s).");
    }

    private static void AppendFindings(StringBuilder builder, IReadOnlyList<AlignmentFinding> findings)
    {
        foreach (var finding in findings)
        {
            var kind = finding.Kind is DriftKind.Patch ? "patch drift" : "minor drift";
            builder.Append("  ").Append(kind).Append("  ").Append(finding.Band)
                .Append(" -> ").AppendLine(finding.TargetVersion);

            foreach (var package in finding.Packages)
            {
                var marker = string.Equals(package.Version, finding.TargetVersion, StringComparison.Ordinal) ? " " : "*";
                builder.Append("  ").Append(marker).Append(' ').Append(package.PackageId).Append(' ')
                    .Append(package.Version).Append(" (line ")
                    .Append(package.Line.ToString(CultureInfo.InvariantCulture)).AppendLine(")");
            }
        }
    }

    private static void AppendFix(StringBuilder builder, IReadOnlyList<FileReport> reports, ToolOptions options)
    {
        var changeCount = 0;
        var fileCount = 0;

        foreach (var report in reports)
        {
            if (report.Changes.IsEmpty)
            {
                continue;
            }

            fileCount++;
            changeCount += report.Changes.Length;
            var header = options.DryRun ? "would change " : "changed ";
            builder.Append(header).AppendLine(DisplayPath(report.File));

            foreach (var change in report.Changes)
            {
                builder.Append("    ").Append(change.PackageId).Append(' ')
                    .Append(change.FromVersion).Append(" -> ").AppendLine(change.ToVersion);
            }
        }

        if (changeCount is 0)
        {
            builder.Append("No version drift in ")
                .Append(reports.Count.ToString(CultureInfo.InvariantCulture))
                .AppendLine(" file(s).");
            return;
        }

        var action = options.DryRun ? "Would align " : "Aligned ";
        builder.Append(action).Append(changeCount.ToString(CultureInfo.InvariantCulture))
            .Append(" package(s) in ").Append(fileCount.ToString(CultureInfo.InvariantCulture))
            .AppendLine(" file(s).");
    }

    private static string RenderJson(IReadOnlyList<FileReport> reports, ToolOptions options)
    {
        var findingCount = 0;
        var changeCount = 0;

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteString("command", options.Command);
            writer.WriteBoolean("dryRun", options.DryRun);
            writer.WriteStartArray("files");

            foreach (var report in reports)
            {
                findingCount += report.Findings.Length;
                changeCount += report.Changes.Length;
                WriteFile(writer, report);
            }

            writer.WriteEndArray();
            writer.WriteNumber("findings", findingCount);
            writer.WriteNumber("changes", changeCount);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void WriteFile(Utf8JsonWriter writer, FileReport report)
    {
        writer.WriteStartObject();
        writer.WriteString("path", DisplayPath(report.File));
        writer.WriteStartArray("findings");
        foreach (var finding in report.Findings)
        {
            WriteFinding(writer, finding);
        }

        writer.WriteEndArray();
        writer.WriteStartArray("changes");
        foreach (var change in report.Changes)
        {
            writer.WriteStartObject();
            writer.WriteString("id", change.PackageId);
            writer.WriteString("from", change.FromVersion);
            writer.WriteString("to", change.ToVersion);
            writer.WriteNumber("line", change.Line);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void WriteFinding(Utf8JsonWriter writer, AlignmentFinding finding)
    {
        writer.WriteStartObject();
        writer.WriteString("kind", finding.Kind is DriftKind.Patch ? "patch" : "minor");
        writer.WriteString("major", finding.Major);
        writer.WriteString("band", finding.Band);
        writer.WriteString("target", finding.TargetVersion);
        writer.WriteStartArray("packages");
        foreach (var package in finding.Packages)
        {
            writer.WriteStartObject();
            writer.WriteString("id", package.PackageId);
            writer.WriteString("version", package.Version);
            writer.WriteNumber("line", package.Line);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static string DisplayPath(string source) =>
        Path.GetRelativePath(Directory.GetCurrentDirectory(), source);
}
