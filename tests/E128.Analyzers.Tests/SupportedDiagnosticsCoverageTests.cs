using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using E128.Analyzers.Design;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class SupportedDiagnosticsCoverageTests
{
    /// <summary>
    ///     Reflection is required: this sweep enumerates every analyzer type and its
    ///     DiagnosticDescriptor fields, so a descriptor that never reaches
    ///     SupportedDiagnostics fails a test instead of shipping silent. The reflection
    ///     lives in helper methods, not in the test body, because E128090 bans
    ///     reflection inside test methods.
    /// </summary>
    public static TheoryData<Type> AnalyzerTypes()
    {
        var data = new TheoryData<Type>();

        foreach (var analyzer in AnalyzerTypeList())
        {
            data.Add(analyzer);
        }

        return data;
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Descriptors_AreUniqueAndWellFormed()
    {
        var owners = new Dictionary<string, string>(StringComparer.Ordinal);
        var offenders = new List<string>();

        foreach (var analyzerType in AnalyzerTypeList())
        {
            foreach (var descriptor in CreateAnalyzer(analyzerType).SupportedDiagnostics)
            {
                ValidateDescriptor(analyzerType, descriptor, owners, offenders);
            }
        }

        Assert.True(offenders.Count is 0, string.Join(Environment.NewLine, offenders));
    }

    private static void ValidateDescriptor(
        Type analyzerType,
        DiagnosticDescriptor descriptor,
        Dictionary<string, string> owners,
        List<string> offenders)
    {
        var owner = owners.GetValueOrDefault(descriptor.Id);
        var label = $"{analyzerType.Name} {descriptor.Id}";
        var crossTypeDuplicate = owner is not null
                                 && !string.Equals(owner, analyzerType.Name, StringComparison.Ordinal);

        string?[] failures =
        [
            IsValidId(descriptor.Id) ? null : $"{analyzerType.Name}: invalid id '{descriptor.Id}'",
            crossTypeDuplicate ? $"duplicate id {descriptor.Id}: {owner} and {analyzerType.Name}" : null,
            HasText(descriptor.Title) ? null : $"{label}: empty title",
            HasText(descriptor.MessageFormat) ? null : $"{label}: empty message",
            HasRelativeHelpLink(descriptor) ? $"{label}: relative help link '{descriptor.HelpLinkUri}'" : null
        ];

        offenders.AddRange(failures.OfType<string>());
        _ = owners.TryAdd(descriptor.Id, analyzerType.Name);
    }

    private static bool HasText(LocalizableString text)
    {
        return !string.IsNullOrWhiteSpace(text.ToString(CultureInfo.InvariantCulture));
    }

    private static bool HasRelativeHelpLink(DiagnosticDescriptor descriptor)
    {
        return !string.IsNullOrEmpty(descriptor.HelpLinkUri)
               && !Uri.TryCreate(descriptor.HelpLinkUri, UriKind.Absolute, out _);
    }

    private static IEnumerable<Type> AnalyzerTypeList()
    {
        var assemblies = new[]
        {
            typeof(GeneratedRegexAnalyzer).Assembly,
            typeof(UnionSwitchDiscardArmAnalyzer).Assembly
        };

        return assemblies
            .SelectMany(LoadTypes)
            .Where(static t => t is { IsAbstract: false, IsInterface: false }
                               && typeof(DiagnosticAnalyzer).IsAssignableFrom(t))
            .Order(TypeComparer.Instance);
    }

    private static IEnumerable<Type> LoadTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException exception)
        {
            throw new InvalidOperationException(
                $"Type load failed for {assembly.GetName().Name}.",
                exception);
        }
    }

    private static bool IsValidId(string id)
    {
        if (id.Length is not 7 || !id.StartsWith("E128", StringComparison.Ordinal))
        {
            return false;
        }

        for (var index = 4; index < id.Length; index++)
        {
            if (!char.IsAsciiDigit(id[index]))
            {
                return false;
            }
        }

        return true;
    }

    [Theory]
    [MemberData(nameof(AnalyzerTypes), MemberType = typeof(SupportedDiagnosticsCoverageTests))]
    [Trait("Category", "CI")]
    public void SupportedDiagnostics_CoversEveryDeclaredDescriptor(Type analyzerType)
    {
        ArgumentNullException.ThrowIfNull(analyzerType);

        var supported = CreateAnalyzer(analyzerType).SupportedDiagnostics;

        Assert.NotEmpty(supported);

        var supportedIds = supported.Select(static d => d.Id).ToHashSet(StringComparer.Ordinal);
        var declaredIds = GetDeclaredDescriptorIds(analyzerType);

        Assert.NotEmpty(declaredIds);

        var missing = declaredIds.Except(supportedIds, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();

        Assert.True(
            missing.Length is 0,
            $"{analyzerType.Name} declares {string.Join(", ", missing)} but never returns them from SupportedDiagnostics, so those rules cannot report.");
    }

    private static DiagnosticAnalyzer CreateAnalyzer(Type analyzerType)
    {
        return (DiagnosticAnalyzer)Activator.CreateInstance(analyzerType)!;
    }

    private static HashSet<string> GetDeclaredDescriptorIds(Type analyzerType)
    {
        var fields = analyzerType.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        var ids = new HashSet<string>(StringComparer.Ordinal);

        foreach (var field in fields)
        {
            if (field.FieldType.Equals(typeof(DiagnosticDescriptor)))
            {
                ids.Add(((DiagnosticDescriptor)field.GetValue(null)!).Id);
            }
        }

        return ids;
    }

    private sealed class TypeComparer : IComparer<Type>
    {
        internal static readonly TypeComparer Instance = new();

        public int Compare(Type? x, Type? y)
        {
            return string.CompareOrdinal(x?.FullName, y?.FullName);
        }
    }
}
