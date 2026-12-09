using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;

namespace PackageAlign;

internal static class PropsLocator
{
    private const string FileName = "Directory.Packages.props";

    private static readonly ImmutableArray<string> DefaultTargets = ["."];

    private static readonly ImmutableHashSet<string> SkippedNames = ImmutableHashSet.Create(
        StringComparer.OrdinalIgnoreCase,
        "bin",
        "obj",
        "artifacts",
        "node_modules",
        ".git",
        ".vs");

    private static readonly EnumerationOptions DirectoryOptions = new()
    {
        AttributesToSkip = FileAttributes.ReparsePoint,
        IgnoreInaccessible = true,
    };

    internal static ImmutableArray<string> Find(ImmutableArray<string> targets)
    {
        var found = ImmutableArray.CreateBuilder<string>();
        foreach (var target in targets.IsDefaultOrEmpty ? DefaultTargets : targets)
        {
            if (File.Exists(target))
            {
                found.Add(Path.GetFullPath(target));
            }
            else if (Directory.Exists(target))
            {
                Walk(target, found);
            }
            else
            {
                throw new DirectoryNotFoundException($"target not found: {target}");
            }
        }

        found.Sort(StringComparer.Ordinal);
        return Deduplicate(found);
    }

    private static void Walk(string root, ImmutableArray<string>.Builder found)
    {
        var pending = new Stack<string>();
        pending.Push(root);

        while (pending.Count > 0)
        {
            var directory = pending.Pop();
            var candidate = Path.Combine(directory, FileName);
            if (File.Exists(candidate))
            {
                found.Add(Path.GetFullPath(candidate));
            }

            foreach (var child in Directory.EnumerateDirectories(directory, "*", DirectoryOptions))
            {
                if (!SkipDirectory(child))
                {
                    pending.Push(child);
                }
            }
        }
    }

    private static bool SkipDirectory(string directory)
    {
        var name = Path.GetFileName(directory);
        return name.StartsWith('.', StringComparison.Ordinal) || SkippedNames.Contains(name);
    }

    private static ImmutableArray<string> Deduplicate(ImmutableArray<string>.Builder files)
    {
        var unique = ImmutableArray.CreateBuilder<string>(files.Count);
        string? previous = null;
        foreach (var file in files)
        {
            if (!string.Equals(file, previous, StringComparison.Ordinal))
            {
                unique.Add(file);
                previous = file;
            }
        }

        return unique.ToImmutable();
    }
}
