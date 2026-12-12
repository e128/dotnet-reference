using System;
using System.Collections.Immutable;
using System.Text.Json;

namespace PrBody;

internal static class SelfTests
{
    private const int ExpectedGateCount = 3;
    private const int ExpectedFileCount = 3;

    internal static SelfTestReport Run()
    {
        var data = CreateFixture();
        var markdown = PrBodyRenderer.RenderMarkdown(data);
        var json = PrBodyRenderer.RenderJson(data);
        var checks = new (string Name, bool Ok)[]
        {
            ("markdown has every section", HasEverySection(markdown)),
            ("markdown groups an analyzer file", markdown.Contains("### Analyzers", StringComparison.Ordinal)),
            ("markdown lists a changed file", markdown.Contains("src/E128.Analyzers/Design/FooAnalyzer.cs", StringComparison.Ordinal)),
            ("markdown names the gates", markdown.Contains("Gates: format, build, test", StringComparison.Ordinal)),
            ("json matches the fixture", JsonMatches(json)),
        };

        var details = ImmutableArray.CreateBuilder<string>();
        var passed = 0;
        var failed = 0;
        foreach (var (name, ok) in checks)
        {
            if (ok)
            {
                passed++;
                details.Add($"PASS {name}");
            }
            else
            {
                failed++;
                details.Add($"FAIL {name}");
            }
        }

        return new SelfTestReport(details.ToImmutable(), passed, failed);
    }

    private static PrBodyData CreateFixture() =>
        new(
            "feature/example",
            "abc123",
            [new CommitInfo("abc1234", "feat: add a thing")],
            [
                new ChangedFile("src/E128.Analyzers/Design/FooAnalyzer.cs", "Analyzers"),
                new ChangedFile("tests/E128.Analyzers.Tests/FooAnalyzerTests.cs", "Tests"),
                new ChangedFile("scripts/check.sh", "Scripts and tools"),
            ],
            ["format", "build", "test"]);

    private static bool HasEverySection(string markdown)
    {
        var sections = new[]
        {
            "## Executive Summary",
            "## Code Changes",
            "## Tests and Tooling",
            "## Review Guide",
            "## Rollback",
            "## Links",
        };

        foreach (var section in sections)
        {
            if (!markdown.Contains(section, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static bool JsonMatches(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        return string.Equals(
                   root.GetProperty("branch").GetString(),
                   "feature/example",
                   StringComparison.Ordinal) &&
               root.GetProperty("gates").GetArrayLength() is ExpectedGateCount &&
               root.GetProperty("files").GetArrayLength() is ExpectedFileCount;
    }
}
