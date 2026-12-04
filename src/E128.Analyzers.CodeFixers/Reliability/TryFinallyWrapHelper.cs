using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Shared try/finally wrap for the acquisition rules. The acquisition statement stays outside
///     the try, every later statement moves inside it, and the cleanup runs in finally.
/// </summary>
internal static class TryFinallyWrapHelper
{
    /// <summary>
    ///     Returns false when the acquisition has no enclosing block or a <c lang="csharp">goto</c>
    ///     crosses the region. A jump would skip the finally or land inside the try.
    /// </summary>
    internal static bool TryGetWrapRegion(
        StatementSyntax acquisition,
        [NotNullWhen(true)] out BlockSyntax? block,
        out int index)
    {
        block = acquisition.Parent as BlockSyntax;
        if (block is null)
        {
            index = -1;
            return false;
        }

        index = block.Statements.IndexOf(acquisition);

        return index >= 0 && !ContainsGoto(block);
    }

    /// <summary>
    ///     Wraps every statement after <paramref name="index" /> in a try block and adds the cleanup
    ///     statements to a finally clause.
    /// </summary>
    internal static async Task<Document> WrapAfterAsync(
        Document document,
        BlockSyntax block,
        int index,
        IEnumerable<StatementSyntax> finallyStatements,
        System.Threading.CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var statements = block.Statements;
        var wrapped = statements.Skip(index + 1).ToArray();
        var leading = SyntaxFactory.TriviaList(SyntaxFactory.ElasticLineFeed);

        if (wrapped.Length > 0)
        {
            leading = wrapped[0].GetLeadingTrivia();
            wrapped[0] = wrapped[0].WithoutLeadingTrivia();
        }

        var finallyBlock = SyntaxFactory.Block(
            finallyStatements.Select(static statement =>
                statement.WithLeadingTrivia(SyntaxFactory.ElasticLineFeed)));
        var finallyClause = SyntaxFactory.FinallyClause(finallyBlock);
        var tryStatement = SyntaxFactory
            .TryStatement(SyntaxFactory.Block(wrapped), default, finallyClause)
            .WithLeadingTrivia(leading)
            .WithAdditionalAnnotations(Formatter.Annotation);

        var newStatements = statements.Take(index + 1).Concat(new[] { tryStatement });
        var newBlock = block.WithStatements(SyntaxFactory.List(newStatements));

        return document.WithSyntaxRoot(root.ReplaceNode(block, newBlock));
    }

    private static bool ContainsGoto(BlockSyntax block)
    {
        foreach (var node in block.DescendantNodes(static child =>
                     child is not AnonymousFunctionExpressionSyntax and not LocalFunctionStatementSyntax))
        {
            if (node is GotoStatementSyntax)
            {
                return true;
            }
        }

        return false;
    }
}
