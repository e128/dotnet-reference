using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Testing;

namespace E128.Analyzers.Tests;

/// <summary>
///     The analyzer test that <see cref="AnalyzerTestRunner" /> runs. It formats every diagnostic
///     message the analyzer under test reports and fails when a format argument is missing, because
///     Roslyn then returns the raw format text with its placeholders. It also keeps the diagnostics of
///     the first verification pass, so the runner can compare their message arguments.
/// </summary>
/// <typeparam name="TAnalyzer">The analyzer under test.</typeparam>
internal sealed partial class MessageCheckedAnalyzerTest<TAnalyzer> : CSharpAnalyzerTest<TAnalyzer, DefaultVerifier>
    where TAnalyzer : DiagnosticAnalyzer, new()
{
    private readonly ImmutableHashSet<string> _ruleIds = ImmutableHashSet.CreateRange(
        StringComparer.Ordinal,
        new TAnalyzer().SupportedDiagnostics.Select(static descriptor => descriptor.Id));

    [GeneratedRegex(@"\{\d+\}", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Placeholder { get; }

    internal ImmutableArray<Diagnostic>? FirstPassDiagnostics { get; private set; }

    /// <summary>
    ///     Asserts that each reported message carries the arguments in <paramref name="expectedArguments" />,
    ///     in source order. A null list asserts nothing.
    /// </summary>
    internal void AssertMessageArguments(IReadOnlyList<object[]>? expectedArguments)
    {
        if (expectedArguments is null)
        {
            return;
        }

        var actual = FirstPassDiagnostics ?? [];
        var expected = actual
            .Zip(expectedArguments, static (diagnostic, arguments) => Diagnostic
                .Create(diagnostic.Descriptor, Location.None, arguments)
                .GetMessage(CultureInfo.InvariantCulture))
            .ToArray();

        Xunit.Assert.Equal(expectedArguments.Count, actual.Length);
        Xunit.Assert.Equal(
            expected,
            actual.Select(static diagnostic => diagnostic.GetMessage(CultureInfo.InvariantCulture)),
            StringComparer.Ordinal);
    }

    protected override ImmutableArray<(Project project, Diagnostic diagnostic)> FilterDiagnostics(
        ImmutableArray<(Project project, Diagnostic diagnostic)> diagnostics)
    {
        var filtered = base.FilterDiagnostics(diagnostics);
        var own = filtered
            .Select(static pair => pair.diagnostic)
            .Where(diagnostic => _ruleIds.Contains(diagnostic.Id))
            .OrderBy(static diagnostic => diagnostic.Location.SourceTree?.FilePath, StringComparer.Ordinal)
            .ThenBy(static diagnostic => diagnostic.Location.SourceSpan.Start)
            .ToImmutableArray();

        foreach (var diagnostic in own)
        {
            AssertFormatted(diagnostic);
        }

        FirstPassDiagnostics ??= own;
        return filtered;
    }

    private static void AssertFormatted(Diagnostic diagnostic)
    {
        var format = diagnostic.Descriptor.MessageFormat.ToString(CultureInfo.InvariantCulture);
        var message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
        Xunit.Assert.False(
            Placeholder.IsMatch(format) && string.Equals(format, message, StringComparison.Ordinal),
            $"{diagnostic.Id} reported a message whose format arguments are missing: {message}");
    }
}
