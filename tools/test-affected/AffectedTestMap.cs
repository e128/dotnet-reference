using System;
using System.Collections.Immutable;
using System.IO;

namespace TestAffected;

internal static class AffectedTestMap
{
    internal static MappingResult Map(ImmutableArray<RepoPath> entries, TestFileIndex index)
    {
        var classes = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
        var unmapped = ImmutableArray.CreateBuilder<string>();
        var fallback = false;

        foreach (var entry in entries)
        {
            var path = entry.Value.Replace('\\', '/');
            if (IsTestPath(path))
            {
                var file = index.FindByPath(path);
                if (file is not null)
                {
                    classes.UnionWith(file.Classes);
                }

                continue;
            }

            if (IsAnalyzerSource(path))
            {
                var match = index.FindByStems(Stems(path));
                if (match.IsEmpty)
                {
                    unmapped.Add(path);
                    fallback = true;
                }
                else
                {
                    classes.UnionWith(match);
                }

                continue;
            }

            if (NeedsFullSuite(path))
            {
                fallback = true;
            }
        }

        var ordered = classes.ToImmutableArray().Sort(StringComparer.Ordinal);
        return new MappingResult(ordered, unmapped.ToImmutable(), fallback);
    }

    internal static bool IsTestPath(string path) =>
        path.StartsWith("tests/", StringComparison.Ordinal);

    internal static bool IsAnalyzerSource(string path) =>
        (path.StartsWith("src/E128.Analyzers/", StringComparison.Ordinal) ||
         path.StartsWith("src/E128.Analyzers.CodeFixers/", StringComparison.Ordinal)) &&
        path.EndsWith(".cs", StringComparison.Ordinal);

    internal static bool NeedsFullSuite(string path) =>
        path.StartsWith("src/E128.Reference", StringComparison.Ordinal) ||
        string.Equals(path, "global.json", StringComparison.Ordinal) ||
        string.Equals(path, "E128.Reference.slnx", StringComparison.Ordinal) ||
        path.EndsWith(".csproj", StringComparison.Ordinal) ||
        path.EndsWith(".props", StringComparison.Ordinal) ||
        path.EndsWith(".targets", StringComparison.Ordinal) ||
        path.EndsWith(".slnx", StringComparison.Ordinal);

    internal static ImmutableArray<string> Stems(string path)
    {
        var stem = Path.GetFileNameWithoutExtension(path);
        var stems = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
        _ = stems.Add(stem);
        AddStripped(stems, stem, "Analyzer");
        AddStripped(stems, stem, "CodeFixProvider");
        AddStripped(stems, stem, "CodeFix");
        AddStripped(stems, stem, "Provider");
        return [.. stems.ToImmutable()];
    }

    private static void AddStripped(
        ImmutableHashSet<string>.Builder stems,
        string stem,
        string suffix)
    {
        if (stem.Length <= suffix.Length || !stem.EndsWith(suffix, StringComparison.Ordinal))
        {
            return;
        }

        _ = stems.Add(stem[..^suffix.Length]);
    }
}
