using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace E128.Analyzers.Testing;

/// <summary>
///     Code fix for E128107 and E128108: removes the whole test method. A low-value test that locks an
///     implementation detail in place is deleted rather than rewritten, so the fix removes the method
///     declaration and leaves the surrounding members untouched.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(LowValueTestCodeFixProvider))]
[Shared]
public sealed class LowValueTestCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [LowValueTestAnalyzer.SuggestionDiagnosticId, LowValueTestAnalyzer.WarningDiagnosticId];

    public override FixAllProvider? GetFixAllProvider()
    {
        return LowValueTestFixAllProvider.Instance;
    }

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        var span = diagnostic.Location.SourceSpan;

        var method = root.FindNode(span).FirstAncestorOrSelf<MethodDeclarationSyntax>();

        if (method is null || XunitTestHelper.GetFactOrTheoryAttribute(method) is null)
        {
            return Task.CompletedTask;
        }

        CodeFixRegistration.Register(context, diagnostic, "Delete the low-value test method", nameof(LowValueTestCodeFixProvider), ct => DeleteMethodAsync(context.Document, span, ct));

        return Task.CompletedTask;
    }

    private static async Task<Document> DeleteMethodAsync(
        Document document,
        TextSpan span,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var method = root.FindNode(span).FirstAncestorOrSelf<MethodDeclarationSyntax>();

        return method is null
            ? document
            : document.WithSyntaxRoot(RemoveMethod(root, method));
    }

    internal static SyntaxNode RemoveMethod(SyntaxNode root, MethodDeclarationSyntax method)
    {
        if (method.Parent is not TypeDeclarationSyntax type
            || type.RemoveNode(method, SyntaxRemoveOptions.KeepUnbalancedDirectives) is not TypeDeclarationSyntax withoutMethod)
        {
            return root.RemoveNode(method, SyntaxRemoveOptions.KeepUnbalancedDirectives) ?? root;
        }

        var index = type.Members.IndexOf(method);

        return root.ReplaceNode(type, TrimBlankLineAround(withoutMethod, index));
    }

    private static TypeDeclarationSyntax TrimBlankLineAround(TypeDeclarationSyntax type, int removedIndex)
    {
        if (removedIndex >= 0 && removedIndex < type.Members.Count)
        {
            var next = type.Members[removedIndex];
            return type.ReplaceNode(next, next.WithLeadingTrivia(WhitespaceOnly(next.GetLeadingTrivia())));
        }

        return type.WithCloseBraceToken(
            type.CloseBraceToken.WithLeadingTrivia(WhitespaceOnly(type.CloseBraceToken.LeadingTrivia)));
    }

    private static SyntaxTriviaList WhitespaceOnly(SyntaxTriviaList trivia)
    {
        foreach (var item in trivia)
        {
            if (!item.IsKind(SyntaxKind.WhitespaceTrivia) && !item.IsKind(SyntaxKind.EndOfLineTrivia))
            {
                return trivia;
            }
        }

        return SyntaxFactory.TriviaList(trivia.Where(static item => item.IsKind(SyntaxKind.WhitespaceTrivia)));
    }
}
