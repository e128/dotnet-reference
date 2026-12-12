using System;
using System.Collections.Immutable;

namespace PrBody;

internal static class FileGroups
{
    private static ImmutableArray<(string Prefix, string Group)> Rules { get; } =
    [
        ("src/E128.Analyzers.CodeFixers/", "Analyzer code fixers"),
        ("src/E128.Analyzers/", "Analyzers"),
        ("src/E128.Reference", "Reference"),
        ("tests/", "Tests"),
        ("scripts/", "Scripts and tools"),
        ("tools/", "Scripts and tools"),
        (".github/", "CI"),
        ("lode/", "Lode"),
        ("docs/", "Docs"),
        ("plans/", "Docs"),
    ];

    internal static ImmutableArray<string> Order { get; } =
    [
        "Analyzers",
        "Analyzer code fixers",
        "Reference",
        "Tests",
        "Scripts and tools",
        "CI",
        "Lode",
        "Docs",
        "Configuration",
        "Other",
    ];

    internal static string Classify(string path)
    {
        foreach (var (prefix, group) in Rules)
        {
            if (path.StartsWith(prefix, StringComparison.Ordinal))
            {
                return group;
            }
        }

        if (path.EndsWith(".md", StringComparison.Ordinal))
        {
            return "Docs";
        }

        if (path.StartsWith("src/", StringComparison.Ordinal) ||
            path.EndsWith(".props", StringComparison.Ordinal) ||
            path.EndsWith(".targets", StringComparison.Ordinal) ||
            path.EndsWith(".csproj", StringComparison.Ordinal) ||
            path.EndsWith(".slnx", StringComparison.Ordinal))
        {
            return "Configuration";
        }

        return "Other";
    }

    internal static int Rank(string group)
    {
        var index = Order.IndexOf(group);
        return index < 0 ? Order.Length : index;
    }
}
