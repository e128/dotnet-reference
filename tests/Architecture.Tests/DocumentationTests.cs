using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Xunit;

namespace Architecture.Tests;

/// <summary>
///     Keeps the hand-written guides true. The checks read <c lang="csharp">docs/</c>, the Lode under
///     <c lang="csharp">lode/</c>, and the instruction tier (AGENTS.md, CLAUDE.md, the rule files, and the shared
///     system prompt). A relative link must resolve, a cited script must exist, and a cited rule ID must appear in
///     the release metadata. Skill and agent files get the link and script checks. Generated pages and the READMEs
///     have their own gates.
/// </summary>
public sealed partial class DocumentationTests
{
    private static readonly ImmutableHashSet<string> PlaceholderScripts =
        ImmutableHashSet.Create(StringComparer.Ordinal, "scripts/foo.sh", "scripts/my-script.sh");

    private static readonly ImmutableHashSet<string> PlaceholderLinks =
        ImmutableHashSet.Create(StringComparer.Ordinal, "relative/path.md");

    private static readonly ImmutableHashSet<string> UnusedRuleIds =
        ImmutableHashSet.Create(StringComparer.Ordinal, "E128095", "E128130", "E128158", "E128308");

    [Fact]
    [Trait("Category", "CI")]
    public async Task EveryRelativeLinkResolves()
    {
        var offenders = ImmutableArray.CreateBuilder<string>();
        foreach (var (relative, line, target) in await MatchesAsync(LinkPattern, AllFiles(), static match => match.Groups[1].Value))
        {
            if (IsExternal(target) || target.Contains('<', StringComparison.Ordinal) || PlaceholderLinks.Contains(target))
            {
                continue;
            }

            var path = target.Split('#')[0];
            var linked = path.Length > 0 && path[0] is '/'
                ? Path.Combine(RepositoryLayout.Root, path.TrimStart('/'))
                : Path.Combine(Path.GetDirectoryName(Path.Combine(RepositoryLayout.Root, relative))!, path);
            if (!File.Exists(linked) && !Directory.Exists(linked))
            {
                offenders.Add(relative + ":" + line.ToString(CultureInfo.InvariantCulture) + ": " + target);
            }
        }

        Assert.True(
            offenders.Count is 0,
            "A relative link does not resolve to a file or directory:"
                + Environment.NewLine
                + string.Join(Environment.NewLine, offenders.ToImmutable()));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task EveryCitedScriptExists()
    {
        var offenders = ImmutableArray.CreateBuilder<string>();
        foreach (var (relative, line, target) in await MatchesAsync(ScriptPattern, AllFiles(), static match => match.Value))
        {
            if (PlaceholderScripts.Contains(target)
                || File.Exists(Path.Combine(RepositoryLayout.Root, target))
                || File.Exists(Path.Combine(Path.GetDirectoryName(Path.Combine(RepositoryLayout.Root, relative))!, target)))
            {
                continue;
            }

            offenders.Add(relative + ":" + line.ToString(CultureInfo.InvariantCulture) + ": " + target);
        }

        Assert.True(offenders.Count is 0, string.Join(Environment.NewLine, offenders.ToImmutable()));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task EveryCitedRuleIsReleased()
    {
        var released = await ReleaseIdsAsync();
        var offenders = ImmutableArray.CreateBuilder<string>();
        foreach (var (relative, line, target) in await MatchesAsync(RulePattern, DocsAndTierFiles(), static match => match.Value))
        {
            if (!released.Contains(target) && !UnusedRuleIds.Contains(target))
            {
                offenders.Add(relative + ":" + line.ToString(CultureInfo.InvariantCulture) + ": " + target);
            }
        }

        Assert.True(offenders.Count is 0, string.Join(Environment.NewLine, offenders.ToImmutable()));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void TheCheckedFilesIncludeTheLodeAndTheInstructionTier()
    {
        var relatives = DocsAndTierFiles()
            .Select(static file => Path.GetRelativePath(RepositoryLayout.Root, file).Replace('\\', '/'))
            .ToImmutableHashSet(StringComparer.Ordinal);

        Assert.Contains("AGENTS.md", relatives);
        Assert.Contains("lode/lode-map.md", relatives);
        Assert.Contains("prompts/SystemPrompt.txt", relatives);
        Assert.Contains(".claude/rules/quality-gates.md", relatives);
        Assert.DoesNotContain(relatives, static path => path.StartsWith("lode/tmp/", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void TheScriptPatternSkipsANestedScriptsDirectory()
    {
        string[] expected = ["scripts/check.sh", "scripts/internal/commit.sh"];
        var actual = ScriptPattern
            .Matches("Run ./scripts/check.sh, then scripts/internal/commit.sh, not .claude/skills/x/scripts/lint.sh.")
            .Select(static match => match.Value)
            .ToArray();

        Assert.Equal(expected, actual);
    }

    [GeneratedRegex(@"\]\((?<target>[^)\s]+)\)", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex LinkPattern { get; }

    [GeneratedRegex(@"(?<![\w-]/)(?<![\w-])scripts/[a-z0-9-]+(?:/[a-z0-9-]+)*\.sh", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ScriptPattern { get; }

    [GeneratedRegex(@"E128\d{3}", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RulePattern { get; }

    private static async Task<ImmutableArray<(string Relative, int Line, string Target)>> MatchesAsync(
        Regex pattern,
        IEnumerable<string> files,
        Func<Match, string> select)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var matches = ImmutableArray.CreateBuilder<(string, int, string)>();
        foreach (var file in files)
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

    private static IEnumerable<string> AllFiles()
    {
        return DocsAndTierFiles()
            .Concat(MarkdownUnder(".claude", "skills"))
            .Concat(MarkdownUnder(".claude", "agents"));
    }

    private static IEnumerable<string> DocsAndTierFiles()
    {
        var root = RepositoryLayout.Root;
        var lodeTmp = Path.Combine(root, "lode", "tmp") + Path.DirectorySeparatorChar;
        return MarkdownUnder("docs")
            .Concat(MarkdownUnder("lode").Where(file => !file.StartsWith(lodeTmp, StringComparison.Ordinal)))
            .Concat(MarkdownUnder(".claude", "rules"))
            .Concat([
                Path.Combine(root, "AGENTS.md"),
                Path.Combine(root, "CLAUDE.md"),
                Path.Combine(root, "prompts", "SystemPrompt.txt"),
            ]);
    }

    private static IEnumerable<string> MarkdownUnder(params string[] parts)
    {
        var directory = Path.Combine([RepositoryLayout.Root, .. parts]);
        return Directory.Exists(directory)
            ? Directory.EnumerateFiles(directory, "*.md", SearchOption.AllDirectories)
            : [];
    }
}
