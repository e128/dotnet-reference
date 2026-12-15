using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace PerfGate;

internal static class BenchmarkReportReader
{
    internal static async Task<IReadOnlyDictionary<string, BenchmarkResult>> ReadDirectoryAsync(string resultsDirectory)
    {
        var paths = EnumerateReportPaths(resultsDirectory);
        var results = new Dictionary<string, BenchmarkResult>(StringComparer.Ordinal);
        foreach (var path in paths)
        {
            var json = await File.ReadAllTextAsync(path, CancellationToken.None).ConfigureAwait(false);
            _ = TryReadJson(json, results);
        }

        if (results.Count is 0)
        {
            throw new InvalidDataException($"No benchmark results found in {resultsDirectory}");
        }

        return results;
    }

    internal static bool TryReadJson(string json, IDictionary<string, BenchmarkResult> results)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind is not JsonValueKind.Object
            || !root.TryGetProperty("Benchmarks", out var benchmarks)
            || benchmarks.ValueKind is not JsonValueKind.Array)
        {
            return false;
        }

        var found = false;
        foreach (var benchmark in benchmarks.EnumerateArray())
        {
            if (!TryReadBenchmark(benchmark, out var result))
            {
                continue;
            }

            if (!results.TryGetValue(result.Name, out var existing)
                || result.AllocatedByteSize < existing.AllocatedByteSize)
            {
                results[result.Name] = result;
            }

            found = true;
        }

        return found;
    }

    private static string[] EnumerateReportPaths(string resultsDirectory)
    {
        if (!Directory.Exists(resultsDirectory))
        {
            throw new DirectoryNotFoundException($"Results directory not found: {resultsDirectory}");
        }

        return [.. Directory.EnumerateFiles(resultsDirectory, "*.json", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)];
    }

    private static bool TryReadBenchmark(JsonElement benchmark, out BenchmarkResult result)
    {
        result = new BenchmarkResult(string.Empty, 0, 0, 0, 0, 0);
        if (benchmark.ValueKind is not JsonValueKind.Object)
        {
            return false;
        }

        var name = ResolveName(benchmark);
        if (name.Length is 0
            || !TryReadStatistics(benchmark, out var mean, out var standardDeviation, out var standardError, out var n)
            || !TryReadAllocated(benchmark, out var allocated))
        {
            return false;
        }

        result = new BenchmarkResult(name, mean, standardDeviation, standardError, n, allocated);
        return true;
    }

    private static bool TryReadStatistics(
        JsonElement benchmark,
        out double mean,
        out double standardDeviation,
        out double standardError,
        out int n)
    {
        mean = 0;
        standardDeviation = 0;
        standardError = 0;
        n = 0;
        if (!benchmark.TryGetProperty("Statistics", out var element)
            || element.ValueKind is not JsonValueKind.Object
            || !TryReadNumber(element, "Mean", out mean))
        {
            return false;
        }

        _ = TryReadNumber(element, "StandardDeviation", out standardDeviation);
        _ = TryReadNumber(element, "StandardError", out standardError);
        n = element.TryGetProperty("N", out var nElement) && nElement.TryGetInt32(out var count) ? count : 0;
        return true;
    }

    private static bool TryReadAllocated(JsonElement benchmark, out double allocated)
    {
        allocated = 0;
        if (!benchmark.TryGetProperty("Memory", out var memory) || memory.ValueKind is not JsonValueKind.Object)
        {
            return false;
        }

        return TryReadNumber(memory, "BytesAllocatedPerOperation", out allocated);
    }

    private static string ResolveName(JsonElement benchmark)
    {
        if (benchmark.TryGetProperty("FullName", out var fullName)
            && fullName.ValueKind is JsonValueKind.String
            && fullName.GetString() is { Length: > 0 } name)
        {
            return name;
        }

        var parts = new List<string>(3);
        TryAddPart(benchmark, "Namespace", parts);
        TryAddPart(benchmark, "Type", parts);
        TryAddPart(benchmark, "Method", parts);
        return string.Join('.', parts);
    }

    private static void TryAddPart(JsonElement element, string property, List<string> parts)
    {
        if (!element.TryGetProperty(property, out var value) || value.ValueKind is not JsonValueKind.String)
        {
            return;
        }

        if (value.GetString() is not { Length: > 0 } text)
        {
            return;
        }

        parts.Add(text);
    }

    private static bool TryReadNumber(JsonElement element, string property, out double value)
    {
        value = 0;
        if (!element.TryGetProperty(property, out var number) || number.ValueKind is not JsonValueKind.Number)
        {
            return false;
        }

        return number.TryGetDouble(out value);
    }
}
