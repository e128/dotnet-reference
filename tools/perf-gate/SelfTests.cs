using System;
using System.Collections.Generic;

namespace PerfGate;

internal static class SelfTests
{
    private const double ExpectedMean = 20_000_000;
    private const double ExpectedAlloc = 5_000_000;
    private const double BaselineStdDev = 200_000;
    private const double BaselineStdErr = 100_000;
    private const double OverThresholdAlloc = 5_075_000;
    private const double AtThresholdAlloc = 5_050_000;
    private const double UnderThresholdAlloc = 5_025_000;
    private const double SlowerMean = 30_000_000;
    private const int SampleIterations = 3;
    private const double Tolerance = 0.001;

    private const string SampleReport = """
        {
          "Benchmarks": [
            {
              "FullName": "E128.Benchmarks.PackageAnalyzerBenchmarks.AllPackageAnalyzersAsync",
              "Method": "AllPackageAnalyzersAsync",
              "Statistics": { "N": 3, "Mean": 20000000, "StandardDeviation": 100000, "StandardError": 50000 },
              "Memory": { "BytesAllocatedPerOperation": 5000000 }
            }
          ]
        }
        """;

    internal static SelfTestReport Run()
    {
        var baseline = CreateBaseline();
        var passed = 0;
        var failures = new List<string>();

        void Check(string name, bool condition)
        {
            if (condition)
            {
                passed++;
                return;
            }

            failures.Add($"FAIL: {name}");
        }

        RunAllocationTests(baseline, Check);
        RunTimeTests(baseline, Check);
        RunParsingTests(Check);

        return new SelfTestReport { Passed = passed, Failed = failures.Count, Failures = failures };
    }

    private static void RunAllocationTests(BaselineFile baseline, Action<string, bool> check)
    {
        check("identical result passes", !Compare(baseline, baseline.Results[0], "linux-arm64").Failed);
        check("identical result has no time warning", !Compare(baseline, baseline.Results[0], "linux-arm64").HasTimeWarnings);
        check("allocation over 1 percent fails", Compare(baseline, baseline.Results[0] with { AllocatedByteSize = OverThresholdAlloc }, "linux-arm64").Failed);
        check("allocation at 1 percent passes", !Compare(baseline, baseline.Results[0] with { AllocatedByteSize = AtThresholdAlloc }, "linux-arm64").Failed);
        check("allocation under 1 percent passes", !Compare(baseline, baseline.Results[0] with { AllocatedByteSize = UnderThresholdAlloc }, "linux-arm64").Failed);
        check("missing benchmark fails", Compare(baseline, baseline.Results[0], "linux-arm64", includeResult: false).Failed);
    }

    private static void RunTimeTests(BaselineFile baseline, Action<string, bool> check)
    {
        var current = baseline.Results[0] with { MeanNs = SlowerMean };
        var report = Compare(baseline, current, "linux-arm64");
        check("time growth warns without failing", !report.Failed && report.HasTimeWarnings);

        var otherRuntime = Compare(baseline, current, "linux-x64");
        check("runtime mismatch skips time warning", !otherRuntime.Failed && !otherRuntime.HasTimeWarnings);
    }

    private static void RunParsingTests(Action<string, bool> check)
    {
        var parsed = new Dictionary<string, BenchmarkResult>(StringComparer.Ordinal);
        check("BDN JSON parses", BenchmarkReportReader.TryReadJson(SampleReport, parsed)
            && parsed.TryGetValue("E128.Benchmarks.PackageAnalyzerBenchmarks.AllPackageAnalyzersAsync", out var result)
            && Math.Abs(result.MeanNs - ExpectedMean) < Tolerance
            && Math.Abs(result.AllocatedByteSize - ExpectedAlloc) < Tolerance);

        var ignored = new Dictionary<string, BenchmarkResult>(StringComparer.Ordinal);
        check("non-report JSON is ignored", !BenchmarkReportReader.TryReadJson("{\"hello\": 1}", ignored));
    }

    private static BaselineFile CreateBaseline()
    {
        return new BaselineFile
        {
            Runtime = "linux-arm64",
            Results = [new BenchmarkResult("Sample.Benchmark", ExpectedMean, BaselineStdDev, BaselineStdErr, SampleIterations, ExpectedAlloc)],
        };
    }

    private static ComparisonReport Compare(
        BaselineFile baseline,
        BenchmarkResult result,
        string runtime,
        bool includeResult = true)
    {
        var current = new Dictionary<string, BenchmarkResult>(StringComparer.Ordinal);
        if (includeResult)
        {
            current[result.Name] = result;
        }

        var options = new ToolOptions
        {
            Command = GateCommand.Compare,
            Runtime = runtime,
            AllocationThresholdPercent = ToolOptions.DefaultAllocationThresholdPercent,
            TimeWarningThresholdPercent = ToolOptions.DefaultTimeThresholdPercent,
        };
        return Comparator.Compare(baseline, current, options);
    }
}
