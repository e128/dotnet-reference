using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace E128.Tools;

internal sealed class RuleCountBuilder
{
    private const string LocalPackageId = "E128.Analyzers";
    private const string LocalProjectFile = "src/E128.Analyzers/E128.Analyzers.csproj";
    private const string PropsFile = "Directory.Packages.props";

    private readonly string _root;

    internal RuleCountBuilder(string root)
    {
        _root = root;
    }

    internal async Task<IReadOnlyList<PackageRuleCount>> BuildAsync()
    {
        var policy = await SeverityPolicy.LoadAsync(_root, CancellationToken.None).ConfigureAwait(false);
        var inspector = new PackageInspector(_root, policy);
        var pins = await ReadPinsAsync().ConfigureAwait(false);

        var counts = new List<PackageRuleCount>(pins.Count + 1);
        foreach (var pin in pins)
        {
            if (pin.Id.Equals(LocalPackageId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var count = await inspector.InspectAsync(pin, CancellationToken.None).ConfigureAwait(false);
            if (count is not null)
            {
                counts.Add(count);
            }
        }

        var local = await LocalRowAsync(inspector).ConfigureAwait(false);
        if (local is not null)
        {
            counts.Add(local);
        }

        counts.Sort(static (left, right) => StringComparer.OrdinalIgnoreCase.Compare(left.PackageId, right.PackageId));
        return counts;
    }

    /// <summary>
    ///     An off-by-default rule with no per-id line, no category key, and no
    ///     bulk key resolves to off. A package bump can add one, and nothing
    ///     else reports it.
    /// </summary>
    internal static IReadOnlyList<string> SilentOffRules(IReadOnlyList<PackageRuleCount> counts)
    {
        var violations = new List<string>(counts.Count);
        foreach (var count in counts)
        {
            foreach (var entry in count.BelowRules)
            {
                if (entry.EndsWith("=off", StringComparison.Ordinal))
                {
                    violations.Add($"{count.PackageId}: {entry[..^"=off".Length]}");
                }
            }
        }

        return violations;
    }

    private async Task<IReadOnlyList<PackagePin>> ReadPinsAsync()
    {
        var path = Path.Combine(_root, PropsFile);
        string[] lines;
        try
        {
            lines = await File.ReadAllLinesAsync(path, CancellationToken.None).ConfigureAwait(false);
        }
        catch (FileNotFoundException exception)
        {
            throw new InvalidOperationException($"Missing {PropsFile} under {_root}", exception);
        }

        var pins = new Dictionary<string, PackagePin>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in lines)
        {
            if (!line.Contains("<PackageVersion Include=", StringComparison.Ordinal))
            {
                continue;
            }

            var id = AttributeValue(line, "Include");
            var version = AttributeValue(line, "Version");
            if (id is null || version is null)
            {
                continue;
            }

            _ = pins.TryAdd(id, new PackagePin(id, version));
        }

        var result = new List<PackagePin>(pins.Values);
        result.Sort(static (left, right) => StringComparer.OrdinalIgnoreCase.Compare(left.Id, right.Id));
        return result;
    }

    private async Task<PackageRuleCount?> LocalRowAsync(PackageInspector inspector)
    {
        var assembly = FindLocalAssembly();
        if (assembly is null)
        {
            return null;
        }

        var version = await LocalVersionAsync().ConfigureAwait(false);
        return inspector.InspectLocal(LocalPackageId, version, assembly);
    }

    private string? FindLocalAssembly()
    {
        var candidates = new[]
        {
            Path.Combine(_root, "artifacts", "bin", LocalPackageId, "release", $"{LocalPackageId}.dll"),
            Path.Combine(_root, "artifacts", "bin", LocalPackageId, "debug", $"{LocalPackageId}.dll"),
        };

        string? newest = null;
        var newestWrite = DateTimeOffset.MinValue;
        foreach (var candidate in candidates)
        {
            if (!File.Exists(candidate))
            {
                continue;
            }

            var write = new DateTimeOffset(File.GetLastWriteTimeUtc(candidate));
            if (write > newestWrite)
            {
                newest = candidate;
                newestWrite = write;
            }
        }

        return newest;
    }

    private async Task<string> LocalVersionAsync()
    {
        var path = Path.Combine(_root, LocalProjectFile);
        string[] lines;
        try
        {
            lines = await File.ReadAllLinesAsync(path, CancellationToken.None).ConfigureAwait(false);
        }
        catch (FileNotFoundException)
        {
            return "source";
        }

        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (!trimmed.StartsWith("<Version>", StringComparison.Ordinal))
            {
                continue;
            }

            var end = trimmed.IndexOf("</Version>", StringComparison.Ordinal);
            if (end > "<Version>".Length)
            {
                return trimmed["<Version>".Length..end];
            }
        }

        return "source";
    }

    private static string? AttributeValue(string line, string name)
    {
        var marker = name + "=\"";
        var start = line.IndexOf(marker, StringComparison.Ordinal);
        if (start < 0)
        {
            return null;
        }

        start += marker.Length;
        var end = line.IndexOf('"', start, StringComparison.Ordinal);
        return end < 0 ? null : line[start..end];
    }
}
