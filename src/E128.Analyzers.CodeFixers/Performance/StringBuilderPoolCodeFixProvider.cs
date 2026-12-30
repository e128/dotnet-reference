using System.Collections.Immutable;
using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128081 needs a manual fix because the pool lifetime and constructor behavior depend on the caller.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(StringBuilderPoolCodeFixProvider))]
[Shared]
public sealed class StringBuilderPoolCodeFixProvider : E128NoOpCodeFixProvider
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [StringBuilderPoolAnalyzer.DiagnosticId];
}
