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

/// <summary>
///     Code fix for E128110: inserts a whole-array
///     <c lang="csharp">CryptographicOperations.ZeroMemory</c> call before the flagged
///     <c lang="csharp">Return</c> call inside its finally block.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(PooledBufferZeroingCodeFixProvider))]
[Shared]
public sealed class PooledBufferZeroingCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [PooledBufferZeroingAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is not InvocationExpressionSyntax invocation
            || invocation.ArgumentList.Arguments.Count is 0)
        {
            return;
        }

        var returnStatement = invocation.FirstAncestorOrSelf<StatementSyntax>();
        if (returnStatement is null
            || returnStatement.Parent is not BlockSyntax block
            || block.Parent is not FinallyClauseSyntax)
        {
            return;
        }

        var buffer = invocation.ArgumentList.Arguments[0].Expression;
        var model = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (model is null
            || buffer is not IdentifierNameSyntax
            || !PooledBufferReturnCodeFixProvider.TryBuildZeroStatement(
                model, buffer, buffer.ToString(), context.CancellationToken, out var zeroingCode))
        {
            return;
        }

        CodeFixRegistration.Register(context, diagnostic, "Zero the buffer before Return", nameof(PooledBufferZeroingCodeFixProvider), ct => ZeroBufferAsync(context.Document, returnStatement, zeroingCode, ct));
    }

    private static async Task<Document> ZeroBufferAsync(
        Document document,
        StatementSyntax returnStatement,
        string zeroingCode,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var zeroStatement = SyntaxFactory
            .ParseStatement(zeroingCode)
            .WithLeadingTrivia(returnStatement.GetLeadingTrivia())
            .WithTrailingTrivia(SyntaxFactory.ElasticLineFeed)
            .WithAdditionalAnnotations(Formatter.Annotation);

        var newRoot = root.InsertNodesBefore(returnStatement, [zeroStatement]);
        newRoot = UsingDirectives.AddIfMissing(newRoot, "System.Security.Cryptography");

        return document.WithSyntaxRoot(newRoot);
    }
}
