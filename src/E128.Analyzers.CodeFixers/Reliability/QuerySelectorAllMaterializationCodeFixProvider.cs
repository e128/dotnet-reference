using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(QuerySelectorAllMaterializationCodeFixProvider))]
[Shared]
public sealed class QuerySelectorAllMaterializationCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [QuerySelectorAllMaterializationAnalyzer.DiagnosticId];

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        RegisterNodeFix<ExpressionSyntax>(
            context,
            root,
            "Add .ToList() to materialize the live DOM collection",
            nameof(QuerySelectorAllMaterializationCodeFixProvider),
            (collection, ct) => ApplyFixAsync(context.Document, collection, ct));

        return Task.CompletedTask;
    }

    private static async Task<Document> ApplyFixAsync(
        Document document,
        ExpressionSyntax liveCollection,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var toListAccess = SyntaxFactory.MemberAccessExpression(
            SyntaxKind.SimpleMemberAccessExpression,
            liveCollection.WithoutTrivia(),
            SyntaxFactory.IdentifierName("ToList"));

        var toListInvocation = SyntaxFactory.InvocationExpression(
                toListAccess,
                SyntaxFactory.ArgumentList())
            .WithTriviaFrom(liveCollection);

        var newRoot = UsingDirectives.AddIfMissing(
            root.ReplaceNode(liveCollection, toListInvocation), "System.Linq");
        return document.WithSyntaxRoot(newRoot);
    }
}
