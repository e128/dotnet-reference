using System;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Code fix for E128175: wraps the statements after a <c lang="csharp">SemaphoreSlim</c> wait
///     in a try block and releases the semaphore in finally.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(SemaphoreReleaseCodeFixProvider))]
[Shared]
public sealed class SemaphoreReleaseCodeFixProvider : E128CodeFixProviderBase
{
    private const string ReleaseName = "Release";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [SemaphoreSlimReleaseAnalyzer.DiagnosticId];

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];

        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is not InvocationExpressionSyntax wait
            || wait.Expression is not MemberAccessExpressionSyntax access
            || !IsSimpleReceiver(access.Expression)
            || wait.FirstAncestorOrSelf<StatementSyntax>() is not { } acquisition
            || SyntaxBoundary.IsInsideNestedFunction(wait, acquisition)
            || !TryFinallyWrapHelper.TryGetWrapRegion(acquisition, out var block, out var index))
        {
            return Task.CompletedTask;
        }

        var receiverText = access.Expression.ToString();
        if (ReleasesReceiverAfter(block, index, receiverText))
        {
            return Task.CompletedTask;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Release the semaphore in finally",
            nameof(SemaphoreReleaseCodeFixProvider),
            ct => FixAsync(context.Document, block, index, receiverText, ct));

        return Task.CompletedTask;
    }

    private static bool IsSimpleReceiver(ExpressionSyntax receiver)
    {
        return receiver is IdentifierNameSyntax or MemberAccessExpressionSyntax or ThisExpressionSyntax or BaseExpressionSyntax;
    }

    private static bool ReleasesReceiverAfter(BlockSyntax block, int index, string receiverText)
    {
        for (var i = index + 1; i < block.Statements.Count; i++)
        {
            foreach (var invocation in block.Statements[i].DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>())
            {
                if (invocation.Expression is MemberAccessExpressionSyntax release
                    && string.Equals(release.Name.Identifier.ValueText, ReleaseName, StringComparison.Ordinal)
                    && string.Equals(release.Expression.ToString(), receiverText, StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static Task<Document> FixAsync(
        Document document,
        BlockSyntax block,
        int index,
        string receiverText,
        CancellationToken cancellationToken)
    {
        var release = SyntaxFactory.ParseStatement($"{receiverText}.{ReleaseName}();");

        return TryFinallyWrapHelper.WrapAfterAsync(document, block, index, [release], cancellationToken);
    }
}
