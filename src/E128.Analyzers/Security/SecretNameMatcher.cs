using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace E128.Analyzers.Security;

internal static class SecretNameMatcher
{
    private const string Separators = "_-. ";

    private const int MinimumWordsForMarker = 2;

    private const int MarkerIndexOffset = 2;

    private static readonly ImmutableArray<string[]> Phrases =
    [
        ["Password"],
        ["Passphrase"],
        ["Secret"],
        ["Token"],
        ["Private", "Key"],
        ["Api", "Key"],
        ["Secret", "Key"],
        ["Secret", "Access", "Key"],
    ];

    private static readonly ImmutableHashSet<string> MarkerWords = ImmutableHashSet.Create(
        StringComparer.OrdinalIgnoreCase,
        "Page",
        "Paging",
        "Cursor",
        "Continuation",
        "Cancellation",
        "Version",
        "Etag",
        "Concurrency",
        "Next",
        "Session",
        "Sync");

    internal static bool IsSecretName(string? name)
    {
        if (name is not { Length: > 0 })
        {
            return false;
        }

        var words = new List<string>(WordSplitter.Split(name, Separators));
        if (words.Count is 0)
        {
            return false;
        }

        words[words.Count - 1] = TrimTrailingDigits(words[words.Count - 1]);
        foreach (var phrase in Phrases)
        {
            if (EndsWith(words, phrase) && !IsMarkedToken(words, phrase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool EndsWith(List<string> words, string[] phrase)
    {
        if (words.Count >= phrase.Length && EndsWithWords(words, phrase))
        {
            return true;
        }

        return phrase.Length > 1
            && words.Count >= 1
            && string.Equals(words[words.Count - 1], string.Concat(phrase), StringComparison.OrdinalIgnoreCase);
    }

    private static bool EndsWithWords(List<string> words, string[] phrase)
    {
        for (var i = 0; i < phrase.Length; i++)
        {
            if (!string.Equals(words[words.Count - phrase.Length + i], phrase[i], StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsMarkedToken(List<string> words, string[] phrase)
    {
        return phrase.Length is 1
            && string.Equals(phrase[0], "Token", StringComparison.Ordinal)
            && words.Count >= MinimumWordsForMarker
            && MarkerWords.Contains(words[words.Count - MarkerIndexOffset]);
    }

    private static string TrimTrailingDigits(string word)
    {
        var end = word.Length;
        while (end > 0 && char.IsDigit(word[end - 1]))
        {
            end--;
        }

        return end is 0 ? word : word.Substring(0, end);
    }
}
