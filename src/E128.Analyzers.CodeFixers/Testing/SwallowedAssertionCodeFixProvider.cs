using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;

namespace E128.Analyzers.Testing;

/// <summary>
///     Code fix for E128172: unwraps a reported catch clause that holds no statements. A catch
///     with a body keeps the policy decline, because rethrow, log, or narrow is a choice.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(SwallowedAssertionCodeFixProvider))]
[Shared]
public sealed class SwallowedAssertionCodeFixProvider : E128CodeFixProviderBase
{
    private const string Title = "Unwrap the try/catch";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [SwallowedAssertionAnalyzer.DiagnosticId];

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);

        if (node.FirstAncestorOrSelf<CatchClauseSyntax>() is not { } catchClause
            || HoldsCode(catchClause)
            || catchClause.Parent is not TryStatementSyntax tryStatement
            || !CanRepair(tryStatement))
        {
            return Task.CompletedTask;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            Title,
            nameof(SwallowedAssertionCodeFixProvider),
            ct => UnwrapAsync(context.Document, catchClause, ct));

        return Task.CompletedTask;
    }

    private static bool HoldsCode(CatchClauseSyntax catchClause)
    {
        return catchClause.Block.Statements.Count is not 0
               || catchClause.DescendantTrivia().Any(static trivia => !IsWhitespaceLike(trivia));
    }

    private static bool IsWhitespaceLike(SyntaxTrivia trivia)
    {
        return trivia.IsKind(SyntaxKind.WhitespaceTrivia)
               || trivia.IsKind(SyntaxKind.EndOfLineTrivia);
    }

    private static async Task<Document> UnwrapAsync(
        Document document,
        CatchClauseSyntax catchClause,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null || catchClause.Parent is not TryStatementSyntax tryStatement)
        {
            return document;
        }

        if (tryStatement.Catches.Count is 1 && tryStatement.Finally is null && CanUnwrap(tryStatement))
        {
            return UnwrapTryStatement(document, root, tryStatement);
        }

        var withoutClause = tryStatement.RemoveNode(catchClause, SyntaxRemoveOptions.KeepNoTrivia);

        return withoutClause is null
            ? document
            : document.WithSyntaxRoot(root.ReplaceNode(tryStatement, withoutClause));
    }

    /// <summary>
    ///     True when the fix leaves a valid try statement. A single catch with no finally must be
    ///     unwrapped, so its parent must hold a statement list. Removing the only handler instead
    ///     would leave a try with no catch and no finally.
    /// </summary>
    private static bool CanRepair(TryStatementSyntax tryStatement)
    {
        return tryStatement.Catches.Count is not 1
               || tryStatement.Finally is not null
               || CanUnwrap(tryStatement);
    }

    private static bool CanUnwrap(TryStatementSyntax tryStatement)
    {
        return tryStatement.Block.Statements.Count is not 0
               && tryStatement.Parent is BlockSyntax or SwitchSectionSyntax
               && !CollidesWithEnclosingScope(tryStatement);
    }

    private static bool CollidesWithEnclosingScope(TryStatementSyntax tryStatement)
    {
        var liftedNames = CollectLiftedNames(tryStatement.Block);
        if (liftedNames.Count is 0)
        {
            return false;
        }

        foreach (var sibling in GetScopeStatements(tryStatement))
        {
            if (sibling == tryStatement)
            {
                continue;
            }

            foreach (var token in sibling.DescendantTokens())
            {
                if (token.IsKind(SyntaxKind.IdentifierToken) && liftedNames.Contains(token.ValueText))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static IEnumerable<StatementSyntax> GetScopeStatements(TryStatementSyntax tryStatement)
    {
        return tryStatement.Parent switch
        {
            BlockSyntax block => block.Statements,
            SwitchSectionSyntax { Parent: SwitchStatementSyntax switchStatement } =>
                switchStatement.Sections.SelectMany(static section => section.Statements),
            SwitchSectionSyntax section => section.Statements,
            _ => []
        };
    }

    private static HashSet<string> CollectLiftedNames(BlockSyntax block)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        foreach (var statement in block.Statements)
        {
            AddLiftedNames(statement, names);
        }

        return names;
    }

    private static void AddLiftedNames(StatementSyntax statement, HashSet<string> names)
    {
        if (statement is LocalFunctionStatementSyntax function)
        {
            names.Add(function.Identifier.ValueText);
            return;
        }

        if (statement is LocalDeclarationStatementSyntax declaration)
        {
            foreach (var declarator in declaration.Declaration.Variables)
            {
                names.Add(declarator.Identifier.ValueText);
            }
        }

        if (statement is not (LocalDeclarationStatementSyntax or ExpressionStatementSyntax or ReturnStatementSyntax or ThrowStatementSyntax))
        {
            return;
        }

        foreach (var designation in statement
                     .DescendantNodes(static node => node is not (AnonymousFunctionExpressionSyntax or QueryExpressionSyntax))
                     .OfType<SingleVariableDesignationSyntax>())
        {
            names.Add(designation.Identifier.ValueText);
        }
    }

    private static Document UnwrapTryStatement(
        Document document,
        SyntaxNode root,
        TryStatementSyntax tryStatement)
    {
        var hoisted = tryStatement.Block.Statements
            .Select(static statement => statement.WithAdditionalAnnotations(Formatter.Annotation))
            .ToArray();
        var newRoot = root.ReplaceNode(tryStatement, hoisted);

        return newRoot is null
            ? document
            : document.WithSyntaxRoot(newRoot);
    }
}
