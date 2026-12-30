using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace E128.Analyzers.Tests;

/// <summary>
///     The omission gate for <see cref="FixtureHarvest" />. A snippet that does not parse after wrapping
///     never reaches the analyzer crash net, so each discard reason holds a recorded count. A newly
///     discarded fixture raises a count and fails. A recovered fixture lowers a count and fails until the
///     record drops with it.
/// </summary>
public sealed class FixtureHarvestOmissionTests
{
    private static readonly FrozenDictionary<string, int> RecordedOmissions = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        [FixtureHarvest.FileScopeOnly] = 287,
        [FixtureHarvest.Fragment] = 94,
    }.ToFrozenDictionary(StringComparer.Ordinal);

    [Fact]
    [Trait("Category", "CI")]
    public async Task Harvest_DiscardsOnlyTheRecordedFixtures()
    {
        var harvest = await FixtureHarvest.ReadAsync(TestContext.Current.CancellationToken);
        var problems = CompareOmissions(CountByReason(harvest.Omissions), RecordedOmissions);
        Assert.True(
            problems is [],
            string.Join(Environment.NewLine, problems) + Environment.NewLine + "Discarded fixtures:" + Environment.NewLine
            + string.Join(Environment.NewLine, harvest.Omissions.Select(static omission => omission.Reason + " " + omission.Origin)));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void OmissionGate_FailsWhenAFixtureIsNewlyDiscarded()
    {
        var reason = FixtureHarvest.OmissionReason("class C { void M( }", TestContext.Current.CancellationToken);
        Assert.NotNull(reason);
        var actual = new Dictionary<string, int>(RecordedOmissions, StringComparer.Ordinal);
        actual[reason]++;

        _ = Assert.Single(CompareOmissions(actual, RecordedOmissions));
        Assert.Empty(CompareOmissions(RecordedOmissions, RecordedOmissions));
    }

    [Theory]
    [InlineData("class C { void M() { } }", null)]
    [InlineData("namespace N;\nclass C { }", null)]
    [InlineData("var x = 1;\nclass C { }", null)]
    [InlineData("System.Console.WriteLine(1);", FixtureHarvest.FileScopeOnly)]
    [InlineData("class C { void M( }", FixtureHarvest.Fragment)]
    [Trait("Category", "CI")]
    public void OmissionReason_ClassifiesTheSnippet(string sample, string? expected)
    {
        Assert.Equal(expected, FixtureHarvest.OmissionReason(sample, TestContext.Current.CancellationToken));
    }

    private static Dictionary<string, int> CountByReason(IEnumerable<FixtureHarvest.Omission> omissions)
    {
        return omissions
            .GroupBy(static omission => omission.Reason, StringComparer.Ordinal)
            .ToDictionary(static group => group.Key, static group => group.Count(), StringComparer.Ordinal);
    }

    private static string[] CompareOmissions(
        IReadOnlyDictionary<string, int> actual,
        IReadOnlyDictionary<string, int> recorded)
    {
        return
        [
            .. recorded.Keys.Union(actual.Keys, StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
                .Select(reason => (Reason: reason, Actual: actual.GetValueOrDefault(reason), Recorded: recorded.GetValueOrDefault(reason)))
                .Where(static entry => entry.Actual != entry.Recorded)
                .Select(static entry => string.Create(
                    CultureInfo.InvariantCulture,
                    $"{entry.Reason}: {entry.Actual} discarded, {entry.Recorded} recorded. {Advice(entry.Actual > entry.Recorded)}"))
        ];
    }

    private static string Advice(bool grew)
    {
        return grew
            ? "Make the new snippet parse inside a namespace block, or raise the record with a reason."
            : "Lower the recorded count.";
    }
}
