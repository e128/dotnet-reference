using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

/// <summary>
///     Code fix for E128212: drops a <c lang="csharp">ToCharArray</c> call that only feeds a
///     <c lang="csharp">foreach</c> source or an element access receiver.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ToCharArrayCodeFixProvider))]
[Shared]
public sealed class ToCharArrayCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [ToCharArrayCopyAnalyzer.DiagnosticId];

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];

        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is not InvocationExpressionSyntax invocation
            || invocation.Expression is not MemberAccessExpressionSyntax access
            || !IsReportedShape(invocation))
        {
            return Task.CompletedTask;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Index or iterate the string directly",
            nameof(ToCharArrayCodeFixProvider),
            ct => ReplaceAsync(context.Document, invocation, access.Expression, ct));

        return Task.CompletedTask;
    }

    private static bool IsReportedShape(ExpressionSyntax invocation)
    {
        var current = invocation;
        while (current.Parent is ParenthesizedExpressionSyntax parenthesized)
        {
            current = parenthesized;
        }

        return current.Parent switch
        {
            ForEachStatementSyntax forEach => ReferenceEquals(forEach.Expression, current),
            ElementAccessExpressionSyntax elementAccess => ReferenceEquals(elementAccess.Expression, current),
            _ => false
        };
    }

    private static async Task<Document> ReplaceAsync(
        Document document,
        InvocationExpressionSyntax invocation,
        ExpressionSyntax receiver,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var replacement = receiver.WithTriviaFrom(invocation);
        return document.WithSyntaxRoot(root.ReplaceNode(invocation, replacement));
    }
}
