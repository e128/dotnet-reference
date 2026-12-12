using System.Collections.Immutable;

namespace TestAffected;

internal sealed record SelfTestCase(
    string Name,
    ImmutableArray<RepoPath> Paths,
    ImmutableArray<string> Classes,
    bool Fallback,
    int Unmapped);
