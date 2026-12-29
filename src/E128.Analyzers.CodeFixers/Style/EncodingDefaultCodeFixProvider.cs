using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Style;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(EncodingDefaultCodeFixProvider))]
[Shared]
public sealed class EncodingDefaultCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [EncodingDefaultAnalyzer.DiagnosticId];

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        RegisterNodeFix<MemberAccessExpressionSyntax>(
            context,
            root,
            "Use UTF-8 without a byte order mark",
            nameof(EncodingDefaultCodeFixProvider),
            CanReplace,
            (memberAccess, _) => Task.FromResult(Replace(context.Document, root, memberAccess)),
            getInnermostNodeForTie: true);

        return Task.CompletedTask;
    }

    private static bool CanReplace(MemberAccessExpressionSyntax memberAccess)
    {
        return !memberAccess.WithoutTrivia().DescendantTrivia().Any(static trivia =>
            trivia.Kind() is not (SyntaxKind.WhitespaceTrivia or SyntaxKind.EndOfLineTrivia));
    }

    private static Document Replace(Document document, SyntaxNode root, MemberAccessExpressionSyntax memberAccess)
    {
        var replacement = SyntaxFactory.ParseExpression(
                "((global::System.Text.Encoding)new global::System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false))")
            .WithTriviaFrom(memberAccess);
        return document.WithSyntaxRoot(root.ReplaceNode(memberAccess, replacement));
    }
}
