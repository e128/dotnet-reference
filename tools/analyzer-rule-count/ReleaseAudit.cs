using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Text;
using System.Text.Json;

namespace E128.Tools;

/// <summary>
///     Reads category and severity for every rule in the locally built analyzer
///     assemblies. The release check diffs this against the release tables.
/// </summary>
internal static class ReleaseAudit
{
    private static readonly ImmutableArray<string> AssemblyNames = ["E128.Analyzers", "E128.Analyzers.Union"];

    internal static IReadOnlyDictionary<string, DescriptorInfo> Read(string root)
    {
        var result = new SortedDictionary<string, DescriptorInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in AssemblyNames)
        {
            var path = FindAssembly(root, name)
                ?? throw new InvalidOperationException(
                    $"Missing {name}.dll under artifacts/bin. Build the solution before the metadata check.");
            foreach (var descriptor in PackageInspector.Descriptors(path))
            {
                result[descriptor.Id] = descriptor;
            }
        }

        return result;
    }

    internal static string RenderJson(IReadOnlyDictionary<string, DescriptorInfo> descriptors)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach (var pair in descriptors)
            {
                writer.WriteStartObject(pair.Key);
                writer.WriteString("category", pair.Value.Category);
                writer.WriteString("severity", CanonicalSeverity(pair.Value.DefaultSeverity));
                writer.WriteBoolean("enabled", pair.Value.Enabled);
                writer.WriteEndObject();
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static string CanonicalSeverity(string value)
    {
        return value.Length is 0 ? value : char.ToUpperInvariant(value[0]) + value[1..];
    }

    private static string? FindAssembly(string root, string name)
    {
        string? newest = null;
        var newestWrite = DateTimeOffset.MinValue;
        foreach (var configuration in new[] { "release", "debug" })
        {
            var path = Path.Combine(root, "artifacts", "bin", name, configuration, name + ".dll");
            if (!File.Exists(path))
            {
                continue;
            }

            var write = new DateTimeOffset(File.GetLastWriteTimeUtc(path));
            if (write > newestWrite)
            {
                newest = path;
                newestWrite = write;
            }
        }

        return newest;
    }
}
