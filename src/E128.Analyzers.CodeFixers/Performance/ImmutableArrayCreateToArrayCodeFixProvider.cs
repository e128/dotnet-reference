using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ImmutableArrayCreateToArrayCodeFixProvider))]
[Shared]
public sealed class ImmutableArrayCreateToArrayCodeFixProvider : E128CodeFixProviderBase
{
    private const string InteropNamespace = "System.Runtime.InteropServices";

    private const string MarshalMetadataName = InteropNamespace + ".ImmutableCollectionsMarshal";

    public override ImmutableArray<string> FixableDiagnosticIds => [ImmutableArrayCreateToArrayAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var invocation = root.FindNode(context.Diagnostics[0].Location.SourceSpan)
            .AncestorsAndSelf()
            .OfType<InvocationExpressionSyntax>()
            .FirstOrDefault();

        if (invocation is null
            || invocation.Expression is MemberAccessExpressionSyntax { Name: GenericNameSyntax })
        {
            return;
        }

        var model = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (model?.Compilation.GetTypeByMetadataName(MarshalMetadataName) is null)
        {
            return;
        }

        CodeFixRegistration.Register(context, context.Diagnostics[0], "Use ImmutableCollectionsMarshal.AsImmutableArray", ImmutableArrayCreateToArrayAnalyzer.DiagnosticId, ct => ApplyFixAsync(context.Document, invocation, ct));
    }

    private static async Task<Document> ApplyFixAsync(
        Document document,
        InvocationExpressionSyntax invocation,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var model = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        var alreadyImported = model is not null
            && !model.LookupNamespacesAndTypes(invocation.SpanStart, name: "ImmutableCollectionsMarshal").IsEmpty;

        var argument = invocation.ArgumentList.Arguments[0].Expression;

        var replacement = SyntaxFactory.InvocationExpression(
            SyntaxFactory.MemberAccessExpression(
                SyntaxKind.SimpleMemberAccessExpression,
                SyntaxFactory.IdentifierName("ImmutableCollectionsMarshal"),
                SyntaxFactory.IdentifierName("AsImmutableArray")),
            SyntaxFactory.ArgumentList(
                SyntaxFactory.SingletonSeparatedList(
                    SyntaxFactory.Argument(argument))));

        var replaced = root.ReplaceNode(invocation, replacement.WithTriviaFrom(invocation));
        var newRoot = alreadyImported ? replaced : UsingDirectives.AddIfMissing(replaced, InteropNamespace);
        return document.WithSyntaxRoot(newRoot);
    }
}
