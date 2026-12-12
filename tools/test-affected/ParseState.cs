using System;
using System.Collections.Immutable;
using System.Linq;

namespace TestAffected;

internal sealed class ParseState
{
    internal string BaseRef { get; set; } = "origin/main";

    internal bool Staged { get; set; }

    internal bool Json { get; set; }

    internal bool Strict { get; set; }

    internal bool SelfTest { get; set; }

    internal bool ShowHelp { get; set; }

    internal ImmutableArray<RepoPath>.Builder Paths { get; } = ImmutableArray.CreateBuilder<RepoPath>();

    internal void AddPaths(string value)
    {
        var parts = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Paths.AddRange(parts.Select(static part => new RepoPath(part)));
    }
}
