using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;

namespace E128.Analyzers.Performance;

/// <summary>
///     Code fix for E128342: removes a ToList or ToArray call on an already materialized value.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(RedundantMaterializationCodeFixProvider))]
[Shared]
public sealed class RedundantMaterializationCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [RedundantMaterializationAnalyzer.DiagnosticId];

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        RegisterNodeFix<InvocationExpressionSyntax>(
            context,
            root,
            "Remove the redundant copy",
            nameof(RedundantMaterializationCodeFixProvider),
            static invocation => invocation.Expression is MemberAccessExpressionSyntax access
                && access.Expression is not (
                    ConditionalExpressionSyntax
                    or ParenthesizedExpressionSyntax { Expression: ConditionalExpressionSyntax }),
            (invocation, cancellationToken) => RemoveAsync(context.Document, invocation, cancellationToken),
            getInnermostNodeForTie: true);

        return Task.CompletedTask;
    }

    private static async Task<Document> RemoveAsync(
        Document document,
        InvocationExpressionSyntax invocation,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null || invocation.Expression is not MemberAccessExpressionSyntax access)
        {
            return document;
        }

        var replacement = access.Expression
            .WithoutTrivia()
            .WithTriviaFrom(invocation)
            .WithAdditionalAnnotations(Formatter.Annotation);

        return document.WithSyntaxRoot(root.ReplaceNode(invocation, replacement));
    }
}
