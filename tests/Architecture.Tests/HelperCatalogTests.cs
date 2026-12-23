using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis.Diagnostics;
using Xunit;

namespace Architecture.Tests;

/// <summary>
///     An agent searches the helper catalog before it writes a helper. A helper missing from the
///     catalog is invisible, so the agent writes a copy. Every <see langword="internal" />
///     <see langword="static" /> class in the three analyzer assemblies needs a catalog row, or a
///     rule-local row that names a declared owner rule.
/// </summary>
public sealed partial class HelperCatalogTests
{
    private const string SharedCatalog = "lode/dotnet/analyzers/shared-helpers.md";
    private const string RuleLocalCatalog = "lode/dotnet/analyzers/rule-local-helpers.md";
    private const string FixerCatalog = "lode/decisions/code-fixers-helpers.md";

    private static readonly ImmutableArray<Assembly> Assemblies =
    [
        ProjectReferenceBaseline.Load("E128.Analyzers"),
        ProjectReferenceBaseline.Load("E128.Analyzers.CodeFixers"),
        ProjectReferenceBaseline.Load("E128.Analyzers.Union")
    ];

    [Fact]
    [Trait("Category", "CI")]
    public async Task EveryHelperClassIsCatalogued()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var catalog = string.Concat(
            await File.ReadAllTextAsync(Path.Combine(RepositoryLayout.Root, SharedCatalog), cancellationToken),
            await File.ReadAllTextAsync(Path.Combine(RepositoryLayout.Root, RuleLocalCatalog), cancellationToken),
            await File.ReadAllTextAsync(Path.Combine(RepositoryLayout.Root, FixerCatalog), cancellationToken));
        var helpers = HelperClassNames().ToArray();
        var missing = Uncatalogued(helpers, catalog);

        Assert.Contains("LoopContext", helpers, StringComparer.Ordinal);
        Assert.Contains("FixSyntax", helpers, StringComparer.Ordinal);
        Assert.True(
            missing.Length is 0,
            $"Add a row to {SharedCatalog}, or to {RuleLocalCatalog} with the owner rule:" + Environment.NewLine + string.Join(Environment.NewLine, missing));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Uncatalogued_NamesAHelperThatOnlyAPrefixMatches()
    {
        var missing = Uncatalogued(["FooHelper", "LoopContext"], "| `LoopContext.IsWithinAnyLoop` | text FooHelpers |");

        Assert.Equal(["FooHelper"], missing);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task EveryRuleLocalRowNamesADeclaredRule()
    {
        var declared = Assemblies
            .SelectMany(LoadTypes)
            .Where(static type => type is { IsAbstract: false } && typeof(DiagnosticAnalyzer).IsAssignableFrom(type))
            .SelectMany(static type => ((DiagnosticAnalyzer)Activator.CreateInstance(type)!).SupportedDiagnostics)
            .Select(static descriptor => descriptor.Id)
            .ToHashSet(StringComparer.Ordinal);

        var rows = await File.ReadAllLinesAsync(Path.Combine(RepositoryLayout.Root, RuleLocalCatalog), TestContext.Current.CancellationToken);
        var unknown = rows
            .Select(static row => RowOwner.Match(row))
            .Where(match => match.Success && !declared.Contains(match.Groups["id"].Value))
            .Select(static match => match.Value)
            .ToArray();

        Assert.True(unknown.Length is 0, "Rule-local rows with an unknown owner: " + string.Join(", ", unknown));
    }

    private static string[] Uncatalogued(IEnumerable<string> helpers, string catalog)
    {
        var named = Identifier.Matches(catalog).Select(static match => match.Value).ToHashSet(StringComparer.Ordinal);
        return [.. helpers.Where(name => !named.Contains(name))];
    }

    private static IEnumerable<string> HelperClassNames()
    {
        return Assemblies
            .SelectMany(LoadTypes)
            .Where(static type => type is { IsAbstract: true, IsSealed: true, IsNested: false, IsPublic: false }
                                  && type.Namespace?.StartsWith("E128.", StringComparison.Ordinal) is true
                                  && !type.Name.Contains('<', StringComparison.Ordinal))
            .Select(static type => type.Name)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal);
    }

    private static Type[] LoadTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException exception)
        {
            throw new InvalidOperationException($"Type load failed for {assembly.GetName().Name}.", exception);
        }
    }
}
