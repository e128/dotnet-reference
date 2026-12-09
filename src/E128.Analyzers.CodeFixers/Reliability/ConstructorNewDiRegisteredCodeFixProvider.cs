using System.Collections.Immutable;
using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Intentional no-op code fix for E128034. The diagnostic flags <see langword="new" /> T() inside a
///     constructor where T is DI-registered. The correct fix adds a constructor parameter, removes the
///     <see langword="new" />, and updates every caller, so the change needs a human decision. This
///     provider registers the diagnostic ID to keep the "Suppress or Configure" lightbulb available,
///     and it offers no action.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ConstructorNewDiRegisteredCodeFixProvider))]
[Shared]
public sealed class ConstructorNewDiRegisteredCodeFixProvider : E128NoOpCodeFixProvider
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [ConstructorNewDiRegisteredAnalyzer.DiagnosticId];
}
