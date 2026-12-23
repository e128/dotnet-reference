using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using ArchUnitNET.Fluent;
using ArchUnitNET.xUnitV3;
using Xunit;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace Architecture.Tests;

/// <summary>
///     A category folder owns its analyzers and its private helpers. A type in one category
///     must not depend on a type in a sibling category, except for the named shared helpers.
/// </summary>
public sealed class CategoryDependencyTests
{
    private static readonly ArchUnitNET.Domain.Architecture Architecture = ProjectReferenceBaseline.Instance;

    private static readonly ImmutableArray<string> Categories =
    [
        "Design",
        "FileSystem",
        "Maintainability",
        "Performance",
        "Reliability",
        "Security",
        "Style",
        "Testing",
        "Unsafe"
    ];

    private static readonly ImmutableArray<(string Source, string Target)> Pairs =
    [
        .. Categories.SelectMany(
            static source => Categories.Where(target => !string.Equals(source, target, StringComparison.Ordinal)),
            static (source, target) => (source, target))
    ];

    private static readonly ImmutableDictionary<string, ImmutableArray<string>> AllowedTargets =
        new Dictionary<string, ImmutableArray<string>>(StringComparer.Ordinal)
        {
            ["Design"] =
            [
                "E128.Analyzers.Reliability.AsyncContractGuard",
                "E128.Analyzers.Style.SequentialRenameFixAllProvider"
            ],
            ["FileSystem"] = [],
            ["Maintainability"] = ["E128.Analyzers.Testing.XunitTestHelper"],
            ["Performance"] =
            [
                "E128.Analyzers.Security.FipsSymbolHelpers",
                "E128.Analyzers.Reliability.AngleSharpCollections"
            ],
            ["Reliability"] =
            [
                "E128.Analyzers.Testing.XunitTestHelper",
                "E128.Analyzers.Testing.AssertionDelegates",
                "E128.Analyzers.Security.FipsSymbolHelpers",
                "E128.Analyzers.Design.ConcreteOnlyDiRegistrationAnalyzer",
                "E128.Analyzers.Performance.LoopHoistHelper"
            ],
            ["Security"] = ["E128.Analyzers.Testing.XunitTestHelper"],
            ["Style"] = ["E128.Analyzers.Testing.XunitTestHelper"],
            ["Testing"] = [],
            ["Unsafe"] = []
        }.ToImmutableDictionary(StringComparer.Ordinal);

    [Fact]
    [Trait("Category", "CI")]
    public void CategoryFolders_ShouldNotDependOnSiblingCategories()
    {
        foreach (var (source, target) in Pairs)
        {
            CheckPair(source, target);
        }
    }

    private static void CheckPair(string source, string target)
    {
        var sourceNamespace = "E128.Analyzers." + source;
        var targetNamespace = "E128.Analyzers." + target;
        var targetTypes = Types().That().ResideInNamespace(targetNamespace);
        foreach (var allowed in AllowedTargets[source])
        {
            if (allowed.StartsWith(targetNamespace + ".", StringComparison.Ordinal))
            {
                targetTypes = targetTypes.And().DoNotHaveFullName(allowed);
            }
        }

        IArchRule rule = Types()
            .That().ResideInNamespace(sourceNamespace)
            .Should().NotDependOnAny(targetTypes);

        rule.Check(Architecture);
    }
}
