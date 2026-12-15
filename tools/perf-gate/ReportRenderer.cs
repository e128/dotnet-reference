using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;

namespace PerfGate;

internal static class ReportRenderer
{
    private const double ByteScale = 1024;
    private const double MegabyteThreshold = ByteScale * ByteScale;
    private const double MillisecondNanoseconds = 1_000_000;
    private const double MicrosecondNanoseconds = 1_000;

    internal static string RenderText(ComparisonReport report)
    {
        var builder = new StringBuilder();
        AppendLine(builder, $"Performance gate: baseline runtime {DisplayRuntime(report.BaselineRuntime)}, current runtime {DisplayRuntime(report.CurrentRuntime)}");
        AppendLine(builder, string.Create(
            CultureInfo.InvariantCulture,
            $"Thresholds: allocation > {report.AllocationThresholdPercent:F1}% fails, time warns above {report.TimeWarningThresholdPercent:F1}% and 2x noise"));

        if (!report.RuntimeMatches)
        {
            AppendLine(builder, "Runtime differs from the baseline: time comparison skipped, allocation comparison applies.");
        }

        foreach (var row in report.Rows)
        {
            var allocationState = row.AllocationRegression ? "REGRESSION" : "ok";
            var timeState = row.TimeWarning ? "warning" : "ok";
            AppendLine(builder, $"{row.Name}: allocated {FormatBytes(row.BaselineAllocatedByteSize)} -> {FormatBytes(row.CurrentAllocatedByteSize)} ({FormatPercent(row.AllocationChangePercent)}) [{allocationState}]; time {FormatTime(row.BaselineMeanNs)} -> {FormatTime(row.CurrentMeanNs)} ({FormatPercent(row.TimeChangePercent)}) [{timeState}]");
        }

        foreach (var name in report.MissingInCurrent)
        {
            AppendLine(builder, $"Missing benchmark in current results: {name}");
        }

        foreach (var name in report.NewInCurrent)
        {
            AppendLine(builder, $"New benchmark without baseline: {name}");
        }

        AppendLine(builder, report.Failed ? "PERF GATE FAIL" : "PERF GATE PASS");
        return builder.ToString();
    }

    internal static string RenderJson(ComparisonReport report)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteString("status", report.Failed ? "fail" : "pass");
            writer.WriteString("baselineRuntime", report.BaselineRuntime);
            writer.WriteString("currentRuntime", report.CurrentRuntime);
            writer.WriteBoolean("runtimeMatches", report.RuntimeMatches);
            writer.WriteNumber("allocationThresholdPercent", report.AllocationThresholdPercent);
            writer.WriteNumber("timeWarningThresholdPercent", report.TimeWarningThresholdPercent);
            writer.WriteBoolean("allocationRegression", report.Failed);
            writer.WriteBoolean("timeWarning", report.HasTimeWarnings);

            writer.WriteStartArray("rows");
            foreach (var row in report.Rows)
            {
                writer.WriteStartObject();
                writer.WriteString("name", row.Name);
                writer.WriteNumber("baselineAllocatedBytes", row.BaselineAllocatedByteSize);
                writer.WriteNumber("currentAllocatedBytes", row.CurrentAllocatedByteSize);
                writer.WriteNumber("allocationChangePercent", row.AllocationChangePercent);
                writer.WriteBoolean("allocationRegression", row.AllocationRegression);
                writer.WriteNumber("baselineMeanNs", row.BaselineMeanNs);
                writer.WriteNumber("currentMeanNs", row.CurrentMeanNs);
                writer.WriteNumber("timeChangePercent", row.TimeChangePercent);
                writer.WriteBoolean("timeWarning", row.TimeWarning);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();

            writer.WriteStartArray("missingInCurrent");
            foreach (var name in report.MissingInCurrent)
            {
                writer.WriteStringValue(name);
            }

            writer.WriteEndArray();

            writer.WriteStartArray("newInCurrent");
            foreach (var name in report.NewInCurrent)
            {
                writer.WriteStringValue(name);
            }

            writer.WriteEndArray();

            writer.WriteEndObject();
            writer.Flush();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static string DisplayRuntime(string runtime)
    {
        return runtime.Length is 0 ? "(unspecified)" : runtime;
    }

    private static string FormatBytes(double bytes)
    {
        if (bytes >= MegabyteThreshold)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bytes / MegabyteThreshold:F2} MB");
        }

        if (bytes >= ByteScale)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bytes / ByteScale:F1} KB");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{bytes:F0} B");
    }

    private static string FormatTime(double nanoseconds)
    {
        return nanoseconds >= MillisecondNanoseconds
            ? string.Create(CultureInfo.InvariantCulture, $"{nanoseconds / MillisecondNanoseconds:F2} ms")
            : string.Create(CultureInfo.InvariantCulture, $"{nanoseconds / MicrosecondNanoseconds:F1} us");
    }

    private static string FormatPercent(double percent)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{percent:+0.0;-0.0;0.0}%");
    }

    private static void AppendLine(StringBuilder builder, string line)
    {
        _ = builder.AppendLine(line);
    }
}
