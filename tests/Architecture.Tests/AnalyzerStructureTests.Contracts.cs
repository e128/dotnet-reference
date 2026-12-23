using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Diagnostics;
using Xunit;

namespace Architecture.Tests;

/// <summary>
///     Severity and fixer registration contracts. A copied descriptor can ship a style rule at Error,
///     and a fixer without its export attributes never loads in the IDE or in
///     <c lang="bash">dotnet format</c>. The rule and fixer tests build their types directly, so
///     neither shape fails them.
/// </summary>
public sealed partial class AnalyzerStructureTests
{
    private const string SeverityDecisionPath = "lode/decisions/analyzer-severity.md";
    private const string SharedAttributeName = "System.Composition.SharedAttribute";

    private static readonly FrozenSet<string> ErrorSeverityIds = new[]
    {
        "E128071", "E128075", "E128142", "E128143", "E128144", "E128145", "E128146", "E128147", "E128148",
        "E128149", "E128150", "E128151",
        "E128021", "E128050", "E128059", "E128063", "E128080", "E128094", "E128156", "E128178", "E128379"
    }.ToFrozenSet(StringComparer.Ordinal);

    private static readonly ImmutableArray<string> FixersOutsideTheBase = ["CorePackageVersionAlignmentCodeFixProvider"];

    /// <summary>
    ///     Error severity breaks a consumer build, so only a policy gate defaults to it. The frozen list
    ///     holds the FIPS set and the shipped exceptions. Each ID has a reason in
    ///     <c lang="text">lode/decisions/analyzer-severity.md</c>.
    /// </summary>
    [Fact]
    [Trait("Category", "CI")]
    public async Task ErrorSeverityIsAllowlisted()
    {
        var actual = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var analyzer in AnalyzerTypes())
        {
            if (Instance(analyzer) is not DiagnosticAnalyzer instance)
            {
                continue;
            }

            foreach (var descriptor in instance.SupportedDiagnostics)
            {
                if (descriptor.DefaultSeverity is DiagnosticSeverity.Error)
                {
                    _ = actual.Add(descriptor.Id);
                }
            }
        }

        var decision = await File.ReadAllTextAsync(
            Path.Combine(RepositoryLayout.Root, SeverityDecisionPath),
            TestContext.Current.CancellationToken);
        var unlisted = actual.Where(static id => !ErrorSeverityIds.Contains(id)).ToArray();
        var stale = ErrorSeverityIds.Where(id => !actual.Contains(id)).Order(StringComparer.Ordinal).ToArray();
        var undocumented = ErrorSeverityIds
            .Where(id => !decision.Contains(id, StringComparison.Ordinal) && !IsInDocumentedRange(id))
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.True(unlisted.Length is 0, "Error severity without a recorded reason: " + string.Join(", ", unlisted));
        Assert.True(stale.Length is 0, "Allowlisted IDs that no longer default to Error: " + string.Join(", ", stale));
        Assert.True(undocumented.Length is 0, $"Allowlisted IDs missing from {SeverityDecisionPath}: " + string.Join(", ", undocumented));
    }

    /// <summary>
    ///     The IDE and <c lang="bash">dotnet format</c> load a fixer through MEF. A fixer without
    ///     <c lang="csharp">[ExportCodeFixProvider]</c> and <c lang="csharp">[Shared]</c> never loads, and
    ///     every fixer test still passes. The export name equals the type name, so a copied attribute
    ///     cannot carry a stale name.
    /// </summary>
    [Fact]
    [Trait("Category", "CI")]
    public void EveryFixerIsExportedAndShared()
    {
        var offenders = TypesIn(FixerAssembly, typeof(CodeFixProvider)).SelectMany(RegistrationViolations).ToArray();

        Assert.True(offenders.Length is 0, string.Join(Environment.NewLine, offenders));
    }

    /// <summary>
    ///     The base owns the fix-all provider and the syntax root fetch. A fixer outside it shows the
    ///     legacy registration shape that the next fixer copies. The allowlist holds the one fixer that
    ///     edits an additional file, which has no C# syntax root.
    /// </summary>
    [Fact]
    [Trait("Category", "CI")]
    public void EveryFixerDerivesFromTheBase()
    {
        var baseType = FixerAssembly.GetType("E128.Analyzers.E128CodeFixProviderBase", throwOnError: true);
        Assert.NotNull(baseType);

        var outside = TypesIn(FixerAssembly, typeof(CodeFixProvider))
            .Where(fixer => !baseType.IsAssignableFrom(fixer))
            .Select(static fixer => fixer.Name)
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.True(
            outside.SequenceEqual(FixersOutsideTheBase, StringComparer.Ordinal),
            "Fixers outside E128CodeFixProviderBase: " + string.Join(", ", outside));
    }

    private static List<string> RegistrationViolations(Type fixer)
    {
        var violations = new List<string>(3);
        CustomAttributeData? export = null;
        var shared = false;
        foreach (var attribute in fixer.GetCustomAttributesData())
        {
            export ??= attribute.AttributeType == typeof(ExportCodeFixProviderAttribute) ? attribute : null;
            shared |= string.Equals(attribute.AttributeType.FullName, SharedAttributeName, StringComparison.Ordinal);
        }

        if (export is null)
        {
            violations.Add(fixer.Name + ": no [ExportCodeFixProvider]");
        }
        else if (!string.Equals(ExportName(export), fixer.Name, StringComparison.Ordinal))
        {
            violations.Add($"{fixer.Name}: export Name is '{ExportName(export)}'");
        }

        if (!shared)
        {
            violations.Add(fixer.Name + ": no [Shared]");
        }

        return violations;
    }

    private static string? ExportName(CustomAttributeData export)
    {
        foreach (var argument in export.NamedArguments)
        {
            if (string.Equals(argument.MemberName, nameof(ExportCodeFixProviderAttribute.Name), StringComparison.Ordinal))
            {
                return argument.TypedValue.Value as string;
            }
        }

        return null;
    }

    private static bool IsInDocumentedRange(string id)
    {
        return string.CompareOrdinal(id, "E128142") >= 0 && string.CompareOrdinal(id, "E128151") <= 0;
    }
}
