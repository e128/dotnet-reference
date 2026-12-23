using System;
using System.Collections.Immutable;
using System.Linq;
using ArchUnitNET.Fluent;
using ArchUnitNET.xUnitV3;
using Xunit;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace Architecture.Tests;

/// <summary>
///     Each production project may use only its direct <c lang="csharp">ProjectReference</c> targets.
///     A transitive project reference is not a compile-time grant to use that assembly.
/// </summary>
public sealed class DirectReferenceBoundaryTests
{
    private const string CoverageTrackerNamespace = "Microsoft.CodeCoverage.Instrumentation.Static.Tracker";

    private static readonly ArchUnitNET.Domain.Architecture Architecture = ProjectReferenceBaseline.Instance;

    private static readonly ImmutableHashSet<(string Source, string Target)> AllowedPairs =
    [
        .. ProjectReferenceGraphTests.DirectReferences.SelectMany(
            static source => source.Value,
            static (source, target) => (source.Key, target))
    ];

    private static readonly ImmutableArray<(string Source, string Target)> Pairs =
    [
        .. ProjectReferenceGraphTests.DirectReferences.SelectMany(
            static source => ProjectReferenceGraphTests.DirectReferences.Keys.Where(
                target => !string.Equals(source.Key, target, StringComparison.Ordinal)
                          && !AllowedPairs.Contains((source.Key, target))),
            static (source, target) => (source.Key, target))
    ];

    [Fact]
    [Trait("Category", "CI")]
    public void Projects_DependOnlyOnDirectReferences()
    {
        foreach (var (source, target) in Pairs)
        {
            IArchRule rule = Types()
                .That().ResideInAssembly(ProjectReferenceBaseline.Load(source))
                .Should().NotDependOnAny(
                    Types().That().ResideInAssembly(ProjectReferenceBaseline.Load(target))
                        .And().DoNotResideInNamespace(CoverageTrackerNamespace));

            rule.Check(Architecture);
        }
    }
}
