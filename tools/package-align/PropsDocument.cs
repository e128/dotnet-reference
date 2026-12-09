using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;

namespace PackageAlign;

internal sealed partial class PropsDocument
{
    private PropsDocument(
        string source,
        string text,
        ImmutableArray<PackageVersionEntry> entries,
        ImmutableArray<string> duplicateIds)
    {
        Source = source;
        Text = text;
        Entries = entries;
        DuplicateIds = duplicateIds;
    }

    internal string Source { get; }

    internal string Text { get; }

    internal ImmutableArray<PackageVersionEntry> Entries { get; }

    internal ImmutableArray<string> DuplicateIds { get; }

    internal static async Task<PropsDocument> LoadAsync(string source, CancellationToken cancellationToken)
    {
        var text = await File.ReadAllTextAsync(source, cancellationToken).ConfigureAwait(false);
        return Parse(source, text);
    }

    internal static PropsDocument Parse(string source, string text)
    {
        var document = XDocument.Parse(text, LoadOptions.SetLineInfo);
        var entries = ImmutableArray.CreateBuilder<PackageVersionEntry>();
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var element in document.Descendants())
        {
            if (!IsPackageVersion(element))
            {
                continue;
            }

            var packageId = (string?)element.Attribute("Include") ?? (string?)element.Attribute("Update");
            var version = (string?)element.Attribute("Version");
            if (packageId is null || version is null)
            {
                continue;
            }

            var line = element is IXmlLineInfo info && info.HasLineInfo() ? info.LineNumber : 0;
            entries.Add(new PackageVersionEntry(packageId, version, line, ConditionChain(element)));
            counts[packageId] = counts.TryGetValue(packageId, out var count) ? count + 1 : 1;
        }

        return new PropsDocument(source, text, entries.ToImmutable(), FindDuplicates(counts));
    }

    private static string ConditionChain(XElement element)
    {
        var conditions = new List<string>();
        for (var current = element; current is not null; current = current.Parent)
        {
            var condition = (string?)current.Attribute("Condition");
            if (!string.IsNullOrWhiteSpace(condition))
            {
                conditions.Add(condition.Trim());
            }
        }

        return string.Join('|', conditions);
    }

    private static ImmutableArray<string> FindDuplicates(Dictionary<string, int> counts)
    {
        var duplicates = ImmutableArray.CreateBuilder<string>();
        foreach (var pair in counts)
        {
            if (pair.Value > 1)
            {
                duplicates.Add(pair.Key);
            }
        }

        return duplicates.ToImmutable();
    }

    internal string Rewrite(IReadOnlyDictionary<string, string> targets) =>
        ElementRegex.Replace(Text, match => RewriteElement(match.Value, targets));

    private static string RewriteElement(string element, IReadOnlyDictionary<string, string> targets)
    {
        var idMatch = IncludeRegex.Match(element);
        if (!idMatch.Success)
        {
            return element;
        }

        var packageId = idMatch.Groups["id"].Value;
        if (!targets.TryGetValue(packageId, out var target))
        {
            return element;
        }

        var versionMatch = VersionRegex.Match(element);
        if (!versionMatch.Success)
        {
            return element;
        }

        var value = versionMatch.Groups["version"];
        if (string.Equals(value.Value, target, StringComparison.Ordinal))
        {
            return element;
        }

        var prefix = element.AsSpan(0, value.Index);
        var suffix = element.AsSpan(value.Index + value.Length);
        return string.Concat(prefix, target, suffix);
    }

    private static bool IsPackageVersion(XElement element) =>
        string.Equals(element.Name.LocalName, "PackageVersion", StringComparison.Ordinal);

    [GeneratedRegex(@"<PackageVersion\b[^>]*>", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ElementRegex { get; }

    [GeneratedRegex(@"\b(?:Include|Update)=""(?<id>[^""]+)""", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex IncludeRegex { get; }

    [GeneratedRegex(@"\bVersion=""(?<version>[^""]+)""", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex VersionRegex { get; }
}
