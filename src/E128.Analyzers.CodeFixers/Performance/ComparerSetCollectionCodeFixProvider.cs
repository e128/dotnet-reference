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
using Microsoft.CodeAnalysis.Editing;
using Microsoft.CodeAnalysis.Text;

namespace E128.Analyzers.Performance;

/// <summary>
///     Code fix for E128226: collapses a comparer set creation and its single Add loop into one
///     collection expression of the form <c lang="csharp">[with(comparer), .. items]</c>. The fix
///     registers only for a foreach loop whose body is exactly the Add statement, an iteration
///     variable as the Add argument, and a plain identifier source.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ComparerSetCollectionCodeFixProvider))]
[Shared]
public sealed class ComparerSetCollectionCodeFixProvider : E128CodeFixProviderBase
{
    private const int CSharp15 = ComparerSetConstructionAnalyzer.MinimumLanguageVersion;

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [ComparerSetConstructionAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true)
                is not BaseObjectCreationExpressionSyntax creation)
        {
            return;
        }

        var rootAndModel = await FixSyntax.GetRootAndSemanticModelAsync(context.Document, context.CancellationToken).ConfigureAwait(false);
        if (rootAndModel is null)
        {
            return;
        }

        var semanticModel = rootAndModel.Value.SemanticModel;
        var cancellationToken = context.CancellationToken;

        if (creation.Parent is not EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator }
            || declarator.Parent is not VariableDeclarationSyntax { Parent: LocalDeclarationStatementSyntax declaration }
            || declaration.Declaration.Variables.Count is not 1
            || declaration.Declaration.Variables[0] != declarator
            || semanticModel.GetDeclaredSymbol(declarator, cancellationToken) is not ILocalSymbol local
            || !IsSupportedLanguage(root.SyntaxTree))
        {
            return;
        }

        if (TryBuildPlan(declaration, creation, local, semanticModel, cancellationToken) is not { } plan)
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Build the set with a collection expression",
            nameof(ComparerSetCollectionCodeFixProvider),
            _ => ApplyAsync(
                context.Document,
                declaration,
                plan.Loop,
                plan.Replacement.WithTriviaFrom(declaration),
                cancellationToken));
    }

    private static bool IsSupportedLanguage(SyntaxTree tree)
    {
        return tree.Options is CSharpParseOptions parseOptions
               && (int)parseOptions.LanguageVersion >= CSharp15;
    }

    private static (StatementSyntax Loop, StatementSyntax Replacement)? TryBuildPlan(
        LocalDeclarationStatementSyntax declaration,
        BaseObjectCreationExpressionSyntax creation,
        ILocalSymbol local,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (BlockScope.GetScope(declaration) is not { } scope
            || CollectAddInvocations(scope, local, semanticModel, cancellationToken) is not { } adds
            || adds.Count is not 1)
        {
            return null;
        }

        var loop = TryMatchFillLoop(adds[0], scope, semanticModel, cancellationToken);
        if (loop is null
            || !FixSyntax.IsInStatementList(loop.Value.Loop)
            || !IsLaterSibling(declaration, loop.Value.Loop)
            || !IsSourceDeclaredBefore(declaration, loop.Value.Source, semanticModel, cancellationToken)
            || IsSetUsedBetween(declaration, loop.Value.Loop, local, semanticModel, cancellationToken)
            || BuildReplacementStatement(declaration, creation, loop.Value.Source, semanticModel, cancellationToken)
                is not { } replacement)
        {
            return null;
        }

        return (loop.Value.Loop, replacement);
    }

    private static bool IsLaterSibling(LocalDeclarationStatementSyntax declaration, StatementSyntax loop)
    {
        return loop.Parent == declaration.Parent
               && loop.SpanStart >= declaration.Span.End;
    }

    private static bool IsSourceDeclaredBefore(
        LocalDeclarationStatementSyntax declaration,
        IdentifierNameSyntax source,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (semanticModel.GetSymbolInfo(source, cancellationToken).Symbol is not ILocalSymbol sourceLocal)
        {
            return true;
        }

        foreach (var reference in sourceLocal.DeclaringSyntaxReferences)
        {
            if (reference.SyntaxTree == declaration.SyntaxTree && reference.Span.Start >= declaration.Span.End)
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsSetUsedBetween(
        LocalDeclarationStatementSyntax declaration,
        StatementSyntax loop,
        ILocalSymbol set,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (declaration.Parent is not { } parent)
        {
            return true;
        }

        var between = TextSpan.FromBounds(declaration.Span.End, loop.SpanStart);

        foreach (var identifier in parent.DescendantNodes(between).OfType<IdentifierNameSyntax>())
        {
            if (between.Contains(identifier.Span)
                && SymbolEqualityComparer.Default.Equals(
                    semanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol,
                    set))
            {
                return true;
            }
        }

        return false;
    }

    private static (ForEachStatementSyntax Loop, IdentifierNameSyntax Source)? TryMatchFillLoop(
        InvocationExpressionSyntax addInvocation,
        SyntaxNode scope,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (FindAddLoop(addInvocation, scope) is not ForEachStatementSyntax loop
            || GetAddStatement(loop) is not { } addStatement
            || addStatement.Expression != addInvocation
            || loop.Expression is not IdentifierNameSyntax source
            || addInvocation.ArgumentList is not { Arguments.Count: 1 } argumentList
            || argumentList.Arguments[0].Expression is not IdentifierNameSyntax item
            || semanticModel.GetDeclaredSymbol(loop, cancellationToken) is not ILocalSymbol iterationVariable
            || !SymbolEqualityComparer.Default.Equals(
                semanticModel.GetSymbolInfo(item, cancellationToken).Symbol,
                iterationVariable))
        {
            return null;
        }

        return (loop, source);
    }

    private static ExpressionStatementSyntax? GetAddStatement(ForEachStatementSyntax loop)
    {
        return loop.Statement switch
        {
            ExpressionStatementSyntax expressionStatement => expressionStatement,
            BlockSyntax { Statements.Count: 1 }
                block when block.Statements[0] is ExpressionStatementSyntax statement => statement,
            _ => null
        };
    }

    private static StatementSyntax? BuildReplacementStatement(
        LocalDeclarationStatementSyntax declaration,
        BaseObjectCreationExpressionSyntax creation,
        IdentifierNameSyntax source,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var declaredType = declaration.Declaration.Type;
        var typeText = declaredType is IdentifierNameSyntax varIdentifier
                && string.Equals(varIdentifier.Identifier.ValueText, "var", StringComparison.Ordinal)
            ? semanticModel.GetTypeInfo(creation, cancellationToken).Type?.ToMinimalDisplayString(semanticModel, declaration.SpanStart)
            : declaredType.ToString();
        if (typeText is null
            || creation.ArgumentList is not { Arguments.Count: 1 } argumentList)
        {
            return null;
        }

        var text = typeText + " " + declaration.Declaration.Variables[0].Identifier.ValueText
                   + " = [with(" + argumentList.Arguments[0].Expression.WithoutTrivia().ToFullString()
                   + "), .. " + source.Identifier.ValueText + "];";

        var replacement = SyntaxFactory.ParseStatement(text, options: declaration.SyntaxTree.Options);
        return replacement.ContainsDiagnostics ? null : replacement;
    }

    private static List<InvocationExpressionSyntax> CollectAddInvocations(
        SyntaxNode scope,
        ILocalSymbol local,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var adds = new List<InvocationExpressionSyntax>();

        foreach (var invocation in scope.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (invocation.Expression is MemberAccessExpressionSyntax access
                && string.Equals(access.Name.Identifier.ValueText, "Add", StringComparison.Ordinal)
                && SymbolEqualityComparer.Default.Equals(
                    semanticModel.GetSymbolInfo(access.Expression, cancellationToken).Symbol,
                    local))
            {
                adds.Add(invocation);
            }
        }

        return adds;
    }

    private static StatementSyntax? FindAddLoop(SyntaxNode node, SyntaxNode scope)
    {
        for (var current = node.Parent; current is not null && current != scope; current = current.Parent)
        {
            if (current is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)
            {
                return null;
            }

            if (current is ForEachStatementSyntax forEach)
            {
                return forEach;
            }

            if (current is ForStatementSyntax forStatement)
            {
                return forStatement;
            }

            if (current is WhileStatementSyntax whileStatement)
            {
                return whileStatement;
            }

            if (current is DoStatementSyntax doStatement)
            {
                return doStatement;
            }
        }

        return null;
    }

    private static async Task<Document> ApplyAsync(
        Document document,
        LocalDeclarationStatementSyntax declaration,
        StatementSyntax loop,
        StatementSyntax replacement,
        CancellationToken cancellationToken)
    {
        var editor = await DocumentEditor.CreateAsync(document, cancellationToken).ConfigureAwait(false);
        editor.ReplaceNode(declaration, replacement);
        editor.RemoveNode(loop);
        return editor.GetChangedDocument();
    }
}
