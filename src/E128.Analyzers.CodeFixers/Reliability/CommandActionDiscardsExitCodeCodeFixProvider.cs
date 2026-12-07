using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(CommandActionDiscardsExitCodeCodeFixProvider))]
[Shared]
public sealed class CommandActionDiscardsExitCodeCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [CommandActionDiscardsExitCodeAnalyzer.DiagnosticId];

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        RegisterNodeFix<AwaitExpressionSyntax>(
            context,
            root,
            "Return the exit code from the command action",
            nameof(CommandActionDiscardsExitCodeCodeFixProvider),
            CanFix,
            (awaitExpression, ct) => ApplyFixAsync(context.Document, awaitExpression, ct),
            getInnermostNodeForTie: true);

        return Task.CompletedTask;
    }

    private static bool CanFix(AwaitExpressionSyntax awaitExpression)
    {
        if (TryGetStatement(awaitExpression) is not { } statement
            || statement.Parent is not BlockSyntax block
            || block.Statements.Last() != statement
            || awaitExpression.FirstAncestorOrSelf<AnonymousFunctionExpressionSyntax>() is not { } anonymous
            || !AnonymousFunctions.HasAsyncModifier(anonymous))
        {
            return false;
        }

        return HasNoOtherExit(block, statement);
    }

    private static bool HasNoOtherExit(BlockSyntax block, ExpressionStatementSyntax statement)
    {
        foreach (var node in block.DescendantNodes(ShouldDescend))
        {
            if (statement.Span.Contains(node.Span))
            {
                continue;
            }

            if (node is ReturnStatementSyntax { Expression: null } || IsDiscardedAwait(node))
            {
                return false;
            }
        }

        return true;
    }

    private static async Task<Document> ApplyFixAsync(
        Document document,
        AwaitExpressionSyntax awaitExpression,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null || TryGetStatement(awaitExpression) is not { } statement)
        {
            return document;
        }

        var returnStatement = SyntaxFactory.ReturnStatement(awaitExpression.WithoutTrivia())
            .WithTriviaFrom(statement);

        return document.WithSyntaxRoot(root.ReplaceNode(statement, returnStatement));
    }

    private static ExpressionStatementSyntax? TryGetStatement(AwaitExpressionSyntax awaitExpression)
    {
        return awaitExpression.Parent switch
        {
            ExpressionStatementSyntax statement => statement,
            AssignmentExpressionSyntax { Parent: ExpressionStatementSyntax assigned } => assigned,
            _ => null
        };
    }

    private static bool IsDiscardedAwait(SyntaxNode node)
    {
        return node switch
        {
            ExpressionStatementSyntax { Expression: AwaitExpressionSyntax } => true,
            AssignmentExpressionSyntax { Parent: ExpressionStatementSyntax, Right: AwaitExpressionSyntax } => true,
            _ => false
        };
    }

    private static bool ShouldDescend(SyntaxNode node)
    {
        return node is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax);
    }
}
