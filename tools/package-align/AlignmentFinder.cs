using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.InteropServices;
using E128.Analyzers.Reliability;

namespace PackageAlign;

internal static class AlignmentFinder
{
    internal static ImmutableArray<AlignmentFinding> Find(
        ImmutableArray<PackageVersionEntry> entries,
        ImmutableArray<string> duplicateIds)
    {
        var duplicateSet = new HashSet<string>(duplicateIds, StringComparer.OrdinalIgnoreCase);
        var groups = Group(entries, duplicateSet);
        var findings = new List<AlignmentFinding>(groups.Count);

        foreach (var candidates in groups.Values)
        {
            var finding = BuildFinding(candidates);
            if (finding is not null)
            {
                findings.Add(finding);
            }
        }

        findings.Sort(CompareFindings);
        return [.. findings];
    }

    internal static ImmutableDictionary<string, string> BuildTargets(ImmutableArray<AlignmentFinding> findings)
    {
        var targets = ImmutableDictionary.CreateBuilder<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var finding in findings)
        {
            foreach (var package in finding.Packages)
            {
                targets[package.PackageId] = finding.TargetVersion;
            }
        }

        return targets.ToImmutable();
    }

    internal static ImmutableArray<PackageChange> BuildChanges(ImmutableArray<AlignmentFinding> findings)
    {
        var changes = ImmutableArray.CreateBuilder<PackageChange>();
        foreach (var finding in findings)
        {
            foreach (var package in finding.Packages)
            {
                if (!string.Equals(package.Version, finding.TargetVersion, StringComparison.Ordinal))
                {
                    changes.Add(new PackageChange(package.PackageId, package.Version, finding.TargetVersion, package.Line));
                }
            }
        }

        return changes.ToImmutable();
    }

    private static Dictionary<string, List<Candidate>> Group(
        ImmutableArray<PackageVersionEntry> entries,
        HashSet<string> duplicateSet)
    {
        var groups = new Dictionary<string, List<Candidate>>(StringComparer.Ordinal);

        foreach (var entry in entries)
        {
            if (duplicateSet.Contains(entry.PackageId)
                || !CorePackageTrain.Contains(entry.PackageId)
                || !CorePackageTrain.TryParseVersion(entry.Version, out var version))
            {
                continue;
            }

            var major = version.Major.ToString(CultureInfo.InvariantCulture);
            var key = major + "|" + entry.Conditions;
            ref var slot = ref CollectionsMarshal.GetValueRefOrAddDefault(groups, key, out _);
            slot ??= [];
            slot.Add(new Candidate(entry, version));
        }

        return groups;
    }

    private static AlignmentFinding? BuildFinding(List<Candidate> candidates)
    {
        var distinct = new Dictionary<string, Version>(candidates.Count, StringComparer.Ordinal);
        var minors = new HashSet<int>(candidates.Count);
        for (var index = 0; index < candidates.Count; index++)
        {
            var candidate = candidates[index];
            distinct[candidate.Version.ToString()] = candidate.Version;
            minors.Add(candidate.Version.Minor);
        }

        if (distinct.Count < 2)
        {
            return null;
        }

        var versions = new List<Version>(distinct.Values);
        var target = Max(versions);
        var kind = minors.Count > 1 ? DriftKind.Minor : DriftKind.Patch;
        var majorText = target.Major.ToString(CultureInfo.InvariantCulture);
        var band = kind is DriftKind.Minor
            ? majorText
            : majorText + "." + target.Minor.ToString(CultureInfo.InvariantCulture);

        var packages = new List<PackageVersionEntry>(candidates.Count);
        for (var index = 0; index < candidates.Count; index++)
        {
            packages.Add(candidates[index].Entry);
        }

        packages.Sort(CompareEntries);
        return new AlignmentFinding(majorText, band, target.ToString(), kind, [.. packages]);
    }

    private static Version Max(List<Version> versions)
    {
        var best = versions[0];
        for (var index = 1; index < versions.Count; index++)
        {
            if (versions[index] > best)
            {
                best = versions[index];
            }
        }

        return best;
    }

    private static int CompareFindings(AlignmentFinding left, AlignmentFinding right)
    {
        var major = string.CompareOrdinal(left.Major, right.Major);
        return major is 0 ? string.CompareOrdinal(left.Band, right.Band) : major;
    }

    private static int CompareEntries(PackageVersionEntry left, PackageVersionEntry right)
    {
        var version = string.CompareOrdinal(left.Version, right.Version);
        return version is 0 ? StringComparer.OrdinalIgnoreCase.Compare(left.PackageId, right.PackageId) : version;
    }

    private sealed record Candidate(PackageVersionEntry Entry, Version Version);
}
