using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Xunit;

namespace Architecture.Tests;

/// <summary>
///     Keeps the hand-written guides under <c lang="csharp">docs/</c> true. A relative link must resolve, a cited
///     script must exist, and a cited rule ID must appear in the release metadata. Generated pages
///     and the READMEs have their own gates.
/// </summary>
public sealed partial class DocumentationTests
{
    [Fact]
    [Trait("Category", "CI")]
    public async Task EveryRelativeLinkResolves()
    {
        var offenders = ImmutableArray.CreateBuilder<string>();
        foreach (var (relative, line, target) in await LinkTargetsAsync())
        {
            if (IsExternal(target))
            {
                continue;
            }

            var linked = Path.Combine(Path.GetDirectoryName(Path.Combine(RepositoryLayout.Root, relative))!, target.Split('#')[0]);
            if (!File.Exists(linked) && !Directory.Exists(linked))
            {
                offenders.Add(relative + ":" + line.ToString(CultureInfo.InvariantCulture) + ": " + target);
            }
        }

        Assert.True(
            offenders.Count is 0,
            "A relative link under docs/ does not resolve to a file or directory:"
                + Environment.NewLine
                + string.Join(Environment.NewLine, offenders.ToImmutable()));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task EveryCitedScriptExists()
    {
        var offenders = ImmutableArray.CreateBuilder<string>();
        foreach (var (relative, line, target) in await ScriptTargetsAsync())
        {
            if (!File.Exists(Path.Combine(RepositoryLayout.Root, target)))
            {
                offenders.Add(relative + ":" + line.ToString(CultureInfo.InvariantCulture) + ": " + target);
            }
        }

        Assert.True(offenders.Count is 0, string.Join(Environment.NewLine, offenders.ToImmutable()));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task EveryCitedRuleIsReleased()
    {
        var released = await ReleaseIdsAsync();
        var offenders = ImmutableArray.CreateBuilder<string>();
        foreach (var (relative, line, target) in await RuleTargetsAsync())
        {
            if (!released.Contains(target))
            {
                offenders.Add(relative + ":" + line.ToString(CultureInfo.InvariantCulture) + ": " + target);
            }
        }

        Assert.True(offenders.Count is 0, string.Join(Environment.NewLine, offenders.ToImmutable()));
    }

    [GeneratedRegex(@"\]\((?<target>[^)\s]+)\)", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex LinkPattern { get; }

    [GeneratedRegex(@"scripts/[a-z0-9-]+(?:/[a-z0-9-]+)*\.sh", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ScriptPattern { get; }

    [GeneratedRegex(@"E128\d{3}", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RulePattern { get; }

    private static Task<ImmutableArray<(string Relative, int Line, string Target)>> LinkTargetsAsync()
    {
        return MatchesAsync(LinkPattern, static match => match.Groups[1].Value);
    }

    private static Task<ImmutableArray<(string Relative, int Line, string Target)>> ScriptTargetsAsync()
    {
        return MatchesAsync(ScriptPattern, static match => match.Value);
    }

    private static Task<ImmutableArray<(string Relative, int Line, string Target)>> RuleTargetsAsync()
    {
        return MatchesAsync(RulePattern, static match => match.Value);
    }

    private static async Task<ImmutableArray<(string Relative, int Line, string Target)>> MatchesAsync(
        Regex pattern,
        Func<Match, string> select)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var matches = ImmutableArray.CreateBuilder<(string, int, string)>();
        foreach (var file in MarkdownFiles())
        {
            var relative = Path.GetRelativePath(RepositoryLayout.Root, file);
            var lines = await File.ReadAllLinesAsync(file, cancellationToken);
            for (var index = 0; index < lines.Length; index++)
            {
                foreach (Match match in pattern.Matches(lines[index]))
                {
                    matches.Add((relative, index + 1, select(match)));
                }
            }
        }

        return matches.ToImmutable();
    }

    private static async Task<HashSet<string>> ReleaseIdsAsync()
    {
        var analyzerDirectory = Path.Combine(RepositoryLayout.Root, "src", "E128.Analyzers");
        string[] names = ["AnalyzerReleases.Shipped.md", "AnalyzerReleases.Unshipped.md"];
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in names)
        {
            var text = await File.ReadAllTextAsync(Path.Combine(analyzerDirectory, name), TestContext.Current.CancellationToken);
            foreach (var token in text.Split([' ', '|', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
            {
                _ = ids.Add(token);
            }
        }

        return ids;
    }

    private static bool IsExternal(string target)
    {
        return target.StartsWith("http", StringComparison.Ordinal)
            || target.StartsWith("mailto:", StringComparison.Ordinal)
            || (target.Length > 0 && target[0] is '#');
    }

    private static string[] MarkdownFiles()
    {
        return Directory.GetFiles(Path.Combine(RepositoryLayout.Root, "docs"), "*.md", SearchOption.AllDirectories);
    }
}
