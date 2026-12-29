using System;

namespace E128.Analyzers.FileSystem;

/// <summary>
///     Classifies names that contain a file system path word rather than a substring of a word.
///     Case changes and nonletters mark word boundaries.
/// </summary>
internal static class PathNamePatterns
{
    internal static bool IsPathName(string name)
    {
        return name.IndexOf("xpath", StringComparison.OrdinalIgnoreCase) < 0
               && (EndsWithWord(name, "path") || EndsWithWord(name, "paths") || ContainsDirectoryWord(name));
    }

    internal static bool IsPathCliName(string name)
    {
        return IsPathName(name)
               || string.Equals(name, "input", StringComparison.OrdinalIgnoreCase)
               || string.Equals(name, "output", StringComparison.OrdinalIgnoreCase)
               || ContainsFileWord(name);
    }

    internal static PathNameKind Classify(string name)
    {
        if (ContainsDirectoryWord(name) || ContainsWord(name, "folder") || ContainsWord(name, "folders"))
        {
            return PathNameKind.Directory;
        }

        return ContainsFileWord(name) ? PathNameKind.File : PathNameKind.Ambiguous;
    }

    private static bool ContainsDirectoryWord(string name)
    {
        return ContainsWord(name, "dir") || ContainsWord(name, "dirs")
               || EndsWithWord(name, "directory") || EndsWithWord(name, "directories");
    }

    private static bool ContainsFileWord(string name)
    {
        return ContainsWord(name, "file") || ContainsWord(name, "files") || ContainsWord(name, "filename");
    }

    private static bool EndsWithWord(string name, string word)
    {
        return name.EndsWith(word, StringComparison.OrdinalIgnoreCase) || ContainsWord(name, word);
    }

    private static bool ContainsWord(string name, string word)
    {
        var index = name.IndexOf(word, StringComparison.OrdinalIgnoreCase);
        while (index >= 0)
        {
            if (IsWordBoundary(name, index) && IsWordBoundary(name, index + word.Length))
            {
                return true;
            }

            index = name.IndexOf(word, index + word.Length, StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }

    private static bool IsWordBoundary(string name, int index)
    {
        if (index is 0 || index == name.Length)
        {
            return true;
        }

        var before = name[index - 1];
        var after = name[index];
        return !char.IsLetter(before) || !char.IsLetter(after)
               || (char.IsUpper(after)
                   && (char.IsLower(before) || (index + 1 < name.Length && char.IsLower(name[index + 1]))));
    }
}
