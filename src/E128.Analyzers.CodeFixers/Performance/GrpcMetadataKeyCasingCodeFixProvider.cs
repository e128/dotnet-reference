using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace E128.Analyzers.Performance;

/// <summary>
///     Code fix for E128373: rewrites the metadata key literal to its lowercase form. The fix declines
///     when the node under the diagnostic is not a string literal with an uppercase ASCII letter.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(GrpcMetadataKeyCasingCodeFixProvider))]
[Shared]
public sealed class GrpcMetadataKeyCasingCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [GrpcMetadataKeyCasingAnalyzer.DiagnosticId];

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];

        var token = root.FindToken(diagnostic.Location.SourceSpan.Start);
        if (token.Parent is not LiteralExpressionSyntax literal
            || !GrpcMetadataKeyCasingAnalyzer.IsUppercaseKeyLiteral(literal))
        {
            return Task.CompletedTask;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Lowercase the metadata key",
            nameof(GrpcMetadataKeyCasingCodeFixProvider),
            ct => LowercaseAsync(context.Document, literal.Span, ct));

        return Task.CompletedTask;
    }

    private static async Task<Document> LowercaseAsync(
        Document document,
        TextSpan span,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root?.FindToken(span.Start).Parent is not LiteralExpressionSyntax literal)
        {
            return document;
        }

        var replacement = SyntaxFactory
            .LiteralExpression(
                SyntaxKind.StringLiteralExpression,
                SyntaxFactory.Literal(GrpcMetadataKeyCasingAnalyzer.ToAsciiLowercase(literal.Token.ValueText)))
            .WithTriviaFrom(literal);

        return document.WithSyntaxRoot(root.ReplaceNode(literal, replacement));
    }
}
