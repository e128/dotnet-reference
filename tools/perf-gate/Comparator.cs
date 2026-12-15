using System;
using System.Collections.Generic;
using System.Linq;

namespace PerfGate;

internal static class Comparator
{
    private const double PercentScale = 100;
    private const double NoiseMultiplier = 2;

    internal static ComparisonReport Compare(
        BaselineFile baseline,
        IReadOnlyDictionary<string, BenchmarkResult> current,
        ToolOptions options)
    {
        var runtimeMatches = string.Equals(baseline.Runtime, options.Runtime, StringComparison.OrdinalIgnoreCase);
        var rows = new List<ComparisonRow>(baseline.Results.Count);
        var missing = new List<string>(baseline.Results.Count);

        foreach (var expected in baseline.Results)
        {
            if (!current.TryGetValue(expected.Name, out var actual))
            {
                missing.Add(expected.Name);
                continue;
            }

            rows.Add(CreateRow(expected, actual, runtimeMatches, options));
        }

        var baselineNames = baseline.Results.Select(static result => result.Name).ToHashSet(StringComparer.Ordinal);
        var newNames = current.Keys
            .Where(name => !baselineNames.Contains(name))
            .Order(StringComparer.Ordinal)
            .ToArray();

        return new ComparisonReport
        {
            BaselineRuntime = baseline.Runtime,
            CurrentRuntime = options.Runtime,
            RuntimeMatches = runtimeMatches,
            AllocationThresholdPercent = options.AllocationThresholdPercent,
            TimeWarningThresholdPercent = options.TimeWarningThresholdPercent,
            Rows = rows,
            MissingInCurrent = missing,
            NewInCurrent = newNames,
        };
    }

    private static ComparisonRow CreateRow(
        BenchmarkResult expected,
        BenchmarkResult actual,
        bool runtimeMatches,
        ToolOptions options)
    {
        var allocationChange = PercentChange(expected.AllocatedByteSize, actual.AllocatedByteSize);
        var timeChange = PercentChange(expected.MeanNs, actual.MeanNs);
        var allocationRegression = IsAllocationRegression(
            expected.AllocatedByteSize,
            actual.AllocatedByteSize,
            options.AllocationThresholdPercent);
        var timeWarning = runtimeMatches
            && IsTimeRegression(expected, actual, timeChange, options.TimeWarningThresholdPercent);

        return new ComparisonRow(
            expected.Name,
            expected.MeanNs,
            actual.MeanNs,
            expected.AllocatedByteSize,
            actual.AllocatedByteSize,
            timeChange,
            allocationChange,
            allocationRegression,
            timeWarning);
    }

    private static double PercentChange(double baseline, double current)
    {
        return baseline > 0 ? (current - baseline) / baseline * PercentScale : 0;
    }

    private static bool IsAllocationRegression(double baseline, double current, double thresholdPercent)
    {
        if (baseline <= 0)
        {
            return current > 0;
        }

        return PercentChange(baseline, current) > thresholdPercent;
    }

    private static bool IsTimeRegression(
        BenchmarkResult baseline,
        BenchmarkResult current,
        double timeChangePercent,
        double thresholdPercent)
    {
        if (baseline.MeanNs <= 0 || timeChangePercent <= 0)
        {
            return false;
        }

        var noisePercent = NoiseMultiplier * Math.Max(
            baseline.StandardDeviationNs / baseline.MeanNs,
            current.StandardDeviationNs / baseline.MeanNs) * PercentScale;
        return timeChangePercent > Math.Max(thresholdPercent, noisePercent);
    }
}
