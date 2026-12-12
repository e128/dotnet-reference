using System.Collections.Immutable;

namespace PrBody;

internal sealed record PrBodyData(
    string Branch,
    string Base,
    ImmutableArray<CommitInfo> Commits,
    ImmutableArray<ChangedFile> Files,
    ImmutableArray<string> Gates);
