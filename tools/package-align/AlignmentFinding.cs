using System.Collections.Immutable;

namespace PackageAlign;

internal sealed record AlignmentFinding(
    string Major,
    string Band,
    string TargetVersion,
    DriftKind Kind,
    ImmutableArray<PackageVersionEntry> Packages);
