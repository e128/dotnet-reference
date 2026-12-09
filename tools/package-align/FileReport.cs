using System.Collections.Immutable;

namespace PackageAlign;

internal sealed record FileReport(
    string File,
    ImmutableArray<AlignmentFinding> Findings,
    ImmutableArray<PackageChange> Changes);
