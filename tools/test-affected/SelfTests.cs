using System;
using System.Collections.Immutable;
using System.Linq;

namespace TestAffected;

internal static class SelfTests
{
    private static ImmutableArray<SelfTestCase> Cases { get; } =
    [
        new(
            "analyzer source selects both test families",
            [new("src/E128.Analyzers/Reliability/AlphaAnalyzer.cs")],
            ["AlphaAnalyzerTests", "AlphaCodeFixTests"],
            false,
            0),
        new(
            "code fix source selects both test families",
            [new("src/E128.Analyzers.CodeFixers/AlphaCodeFixProvider.cs")],
            ["AlphaAnalyzerTests", "AlphaCodeFixTests"],
            false,
            0),
        new(
            "test change selects its class",
            [new("tests/E128.Analyzers.Tests/BarTests.cs")],
            ["BarTests"],
            false,
            0),
        new(
            "unmapped analyzer helper falls back",
            [new("src/E128.Analyzers/Reliability/UnknownHelper.cs")],
            [],
            true,
            1),
        new(
            "solution change falls back",
            [new("E128.Reference.slnx")],
            [],
            true,
            0),
        new(
            "docs change selects nothing",
            [new("lode/summary.md")],
            [],
            false,
            0),
        new(
            "central package file falls back",
            [new("Directory.Packages.props")],
            [],
            true,
            0),
        new(
            "reference source falls back",
            [new("src/E128.Reference.Web/Program.cs")],
            [],
            true,
            0),
    ];

    internal static SelfTestReport Run()
    {
        var index = TestFileIndex.FromFiles(
        [
            new TestFile("tests/E128.Analyzers.Tests/AlphaAnalyzerTests.cs", ["AlphaAnalyzerTests"]),
            new TestFile("tests/E128.Analyzers.Tests/AlphaCodeFixTests.cs", ["AlphaCodeFixTests"]),
            new TestFile("tests/E128.Analyzers.Tests/BarTests.cs", ["BarTests"]),
        ]);

        var details = ImmutableArray.CreateBuilder<string>();
        var passed = 0;
        var failed = 0;
        foreach (var test in Cases)
        {
            var result = AffectedTestMap.Map(test.Paths, index);
            var ok = result.Classes.SequenceEqual(test.Classes, StringComparer.Ordinal) &&
                     result.Fallback == test.Fallback &&
                     result.Unmapped.Length == test.Unmapped;
            if (ok)
            {
                passed++;
                details.Add($"PASS {test.Name}");
            }
            else
            {
                failed++;
                details.Add($"FAIL {test.Name}: {result.Describe()}");
            }
        }

        return new SelfTestReport(details.ToImmutable(), passed, failed);
    }
}
