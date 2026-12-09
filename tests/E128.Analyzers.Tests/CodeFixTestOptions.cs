using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;

namespace E128.Analyzers.Tests;

/// <summary>
///     The non-default settings for one code fix test run. Every value is optional.
/// </summary>
internal sealed record CodeFixTestOptions
{
    internal int? FixAllIterations { get; init; }

    internal int? FixAllInDocumentIterations { get; init; }

    internal IEnumerable<DiagnosticResult>? FixedExpected { get; init; }

    internal IEnumerable<string>? Sources { get; init; }

    internal IEnumerable<(string Name, string Source, string FixedSource)>? Documents { get; init; }

    internal LanguageVersion? LanguageVersion { get; init; }

    internal IEnumerable<string>? SuppressedDiagnosticIds { get; init; }

    internal CompilerDiagnostics? CompilerDiagnostics { get; init; }

    internal TestBehaviors TestBehaviors { get; init; }

    internal string? CodeActionEquivalenceKey { get; init; }

    internal int? CodeActionIndex { get; init; }

    /// <summary>
    ///     Markup handling for the diagnostic markers. Use
    ///     <see cref="MarkupOptions.UseFirstDescriptor" /> when several descriptors share an ID.
    /// </summary>
    internal MarkupOptions? MarkupOptions { get; init; }

    internal bool? AllowUnsafe { get; init; }

    internal (string Name, string Content)? AnalyzerConfig { get; init; }

    internal OutputKind? OutputKind { get; init; }

    internal IEnumerable<MetadataReference>? AdditionalReferences { get; init; }

    /// <summary>
    ///     Diagnostic IDs that may survive the fix. When set, the runner also
    ///     compiles the fixed code with every E128 analyzer and fails on any
    ///     diagnostic that this set does not name. An empty set allows none.
    /// </summary>
    internal IEnumerable<string>? ResidualDiagnosticIds { get; init; }
}
