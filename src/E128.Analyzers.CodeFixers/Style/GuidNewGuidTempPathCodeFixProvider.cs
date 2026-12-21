using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Style;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(GuidNewGuidTempPathCodeFixProvider))]
[Shared]
public sealed class GuidNewGuidTempPathCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [GuidNewGuidTempPathAnalyzer.DiagnosticId];

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        foreach (var diagnostic in context.Diagnostics)
        {
            var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
            if (node is not InvocationExpressionSyntax)
            {
                continue;
            }

            CodeFixRegistration.Register(context, diagnostic, "Replace with Path.GetRandomFileName()", "ReplaceWithGetRandomFileName", ct => ReplaceWithGetRandomFileNameAsync(context.Document, root, node, ct));
        }

        return Task.CompletedTask;
    }

    private static Task<Document> ReplaceWithGetRandomFileNameAsync(
        Document document,
        SyntaxNode root,
        SyntaxNode node,
        CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        var replacement = SyntaxFactory.InvocationExpression(
                SyntaxFactory.MemberAccessExpression(
                    SyntaxKind.SimpleMemberAccessExpression,
                    SyntaxFactory.IdentifierName("Path"),
                    SyntaxFactory.IdentifierName("GetRandomFileName")))
            .WithTriviaFrom(node);

        var newRoot = root.ReplaceNode(node, replacement);
        return Task.FromResult(document.WithSyntaxRoot(newRoot));
    }
}
