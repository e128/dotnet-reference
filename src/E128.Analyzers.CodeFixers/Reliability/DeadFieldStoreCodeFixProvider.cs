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
///     Code fix for E128250: deletes the reported first assignment, whose value a later statement
///     in the same block overwrites before any read.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(DeadFieldStoreCodeFixProvider))]
[Shared]
public sealed class DeadFieldStoreCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [DeadFieldStoreAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];

        if (root.FindNode(diagnostic.Location.SourceSpan) is not AssignmentExpressionSyntax assignment
            || assignment.FirstAncestorOrSelf<ExpressionStatementSyntax>() is not { } statement
            || statement.Parent is not BlockSyntax block
            || !DeadFieldStoreAnalyzer.IsOwnInstanceTarget(assignment.Left))
        {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (semanticModel is null
            || !IsOverwrittenLater(assignment, statement, block, semanticModel, context.CancellationToken)
            || !IsSideEffectFree(assignment.Right, semanticModel, context.CancellationToken))
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Remove the dead assignment",
            nameof(DeadFieldStoreCodeFixProvider),
            ct => RemoveStatementAsync(context.Document, statement, ct));
    }

    private static bool IsOverwrittenLater(
        AssignmentExpressionSyntax assignment,
        ExpressionStatementSyntax statement,
        BlockSyntax block,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (semanticModel.GetSymbolInfo(assignment.Left, cancellationToken).Symbol is not IFieldSymbol field)
        {
            return false;
        }

        foreach (var next in block.Statements.SkipWhile(candidate => candidate != statement).Skip(1))
        {
            if (next is ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax later }
                && later.IsKind(SyntaxKind.SimpleAssignmentExpression)
                && DeadFieldStoreAnalyzer.IsOwnInstanceTarget(later.Left)
                && SymbolEqualityComparer.Default.Equals(semanticModel.GetSymbolInfo(later.Left, cancellationToken).Symbol, field))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     True when every expression of the right side reads a literal, a local, a parameter, or a
    ///     field. A getter, an indexer, or a call can carry a side effect, so the fix declines a
    ///     right side that binds to anything else.
    /// </summary>
    private static bool IsSideEffectFree(
        ExpressionSyntax right,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        foreach (var node in right.DescendantNodesAndSelf())
        {
            if (node is LiteralExpressionSyntax or ThisExpressionSyntax or ParenthesizedExpressionSyntax)
            {
                continue;
            }

            if (node is not ExpressionSyntax expression
                || semanticModel.GetSymbolInfo(expression, cancellationToken).Symbol
                is not (IFieldSymbol or IParameterSymbol or ILocalSymbol))
            {
                return false;
            }
        }

        return true;
    }

    private static async Task<Document> RemoveStatementAsync(
        Document document,
        ExpressionStatementSyntax statement,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null || statement.Parent is not BlockSyntax block)
        {
            return document;
        }

        var index = block.Statements.IndexOf(statement);
        if (index < 0)
        {
            return document;
        }

        var newBlock = block.WithStatements(block.Statements.RemoveAt(index));
        if (root.ReplaceNode(block, newBlock) is not { } newRoot)
        {
            return document;
        }

        return document.WithSyntaxRoot(newRoot);
    }
}
