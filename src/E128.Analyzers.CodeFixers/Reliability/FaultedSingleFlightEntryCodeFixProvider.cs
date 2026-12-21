using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;

namespace E128.Analyzers.Reliability;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(FaultedSingleFlightEntryCodeFixProvider))]
[Shared]
public sealed class FaultedSingleFlightEntryCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [FaultedSingleFlightEntryAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is not InvocationExpressionSyntax setException
            || setException.FirstAncestorOrSelf<StatementSyntax>() is not { } statement
            || !FixSyntax.IsInStatementList(statement)
            || setException.FirstAncestorOrSelf<CatchClauseSyntax>() is not { } catchClause)
        {
            return;
        }

        var rootAndModel = await FixSyntax.GetRootAndSemanticModelAsync(context.Document, context.CancellationToken).ConfigureAwait(false);
        if (rootAndModel is null)
        {
            return;
        }

        var model = rootAndModel.Value.SemanticModel;
        if (SingleFlightEntryAnalysis.FindEntry(setException, model, context.CancellationToken) is not { } entry
            || !SingleFlightEntryCatchAnalysis.IsRepeatableKey(entry.Key, catchClause, model, context.CancellationToken))
        {
            return;
        }

        var keyText = entry.Key.WithoutTrivia().ToString();
        var removal = SyntaxFactory
            .ParseStatement($"_ = {entry.Map.Name}.TryRemove({keyText}, out _);")
            .WithLeadingTrivia(FixSyntax.TrailingWhitespace(statement.GetLeadingTrivia()))
            .WithTrailingTrivia(SyntaxFactory.LineFeed)
            .WithAdditionalAnnotations(Formatter.Annotation);

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Remove the faulted entry",
            nameof(FaultedSingleFlightEntryCodeFixProvider),
            cancellationToken => RemoveEntryAsync(context.Document, root, statement, removal, cancellationToken));
    }

    private static Task<Document> RemoveEntryAsync(
        Document document,
        SyntaxNode root,
        StatementSyntax statement,
        StatementSyntax removal,
        CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        var newRoot = root.InsertNodesBefore(statement, [removal]);
        return Task.FromResult(newRoot is null ? document : document.WithSyntaxRoot(newRoot));
    }
}
