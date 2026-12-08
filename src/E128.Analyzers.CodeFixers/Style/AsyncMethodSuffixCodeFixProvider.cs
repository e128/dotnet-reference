using System;
using System.Collections.Immutable;
using System.Composition;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Rename;

namespace E128.Analyzers.Style;

/// <summary>
///     Code fix for E128300: renames a private method so its Async suffix matches its return type.
///     The analyzer marks a diagnostic rename-safe only for a private, non-partial method whose new
///     name collides with no member of the type. A public, protected, or internal method keeps its
///     name, because a rename changes the public contract. A local function keeps its name too.
///     Uses Renamer.RenameSymbolAsync to update every caller.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(AsyncMethodSuffixCodeFixProvider))]
[Shared]
public sealed class AsyncMethodSuffixCodeFixProvider : E128CodeFixProviderBase
{
    private static readonly SequentialRenameFixAllProvider FixAllProvider =
        new(static (diagnostic, _) => ReadSafeName(diagnostic), nameof(AsyncMethodSuffixCodeFixProvider));

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [AsyncMethodSuffixAnalyzer.DiagnosticId];

    public override FixAllProvider GetFixAllProvider()
    {
        return FixAllProvider;
    }

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (ReadSafeName(diagnostic) is not { } newName)
        {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (semanticModel is null)
        {
            return;
        }

        var node = root.FindNode(diagnostic.Location.SourceSpan);
        if (semanticModel.GetDeclaredSymbol(node, context.CancellationToken) is not IMethodSymbol method)
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            $"Rename to '{newName}'",
            nameof(AsyncMethodSuffixCodeFixProvider),
            ct => Renamer.RenameSymbolAsync(
                context.Document.Project.Solution,
                method,
                new SymbolRenameOptions(),
                newName,
                ct));
    }

    private static string? ReadSafeName(Diagnostic diagnostic)
    {
        if (!diagnostic.Properties.TryGetValue(AsyncMethodSuffixAnalyzer.RenameSafeKey, out var safe)
            || !string.Equals(safe, AsyncMethodSuffixAnalyzer.RenameSafeValue, StringComparison.Ordinal)
            || !diagnostic.Properties.TryGetValue(AsyncMethodSuffixAnalyzer.SuggestedNameKey, out var name)
            || string.IsNullOrEmpty(name))
        {
            return null;
        }

        return name;
    }
}
