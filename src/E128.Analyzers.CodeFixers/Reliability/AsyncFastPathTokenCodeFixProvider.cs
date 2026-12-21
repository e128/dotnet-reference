using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;

namespace E128.Analyzers.Reliability;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(AsyncFastPathTokenCodeFixProvider))]
[Shared]
public sealed class AsyncFastPathTokenCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [AsyncFastPathTokenAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is not SyntaxNode node
            || node.FirstAncestorOrSelf<MethodDeclarationSyntax>() is not { Body: { } body } method
            || !method.Modifiers.Any(SyntaxKind.AsyncKeyword)
            || !AllReturnsAcquire(body))
        {
            return;
        }

        var rootAndModel = await FixSyntax.GetRootAndSemanticModelAsync(context.Document, context.CancellationToken).ConfigureAwait(false);
        if (rootAndModel is null)
        {
            return;
        }

        var semanticModel = rootAndModel.Value.SemanticModel;
        if (semanticModel.GetDeclaredSymbol(method, context.CancellationToken) is not IMethodSymbol symbol
            || FindTokenParameter(symbol) is not { } tokenParameter)
        {
            return;
        }

        var tokenText = ParameterText(method, tokenParameter, semanticModel, context.CancellationToken);
        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Check the cancellation token first",
            nameof(AsyncFastPathTokenCodeFixProvider),
            cancellationToken => InsertCheckAsync(context.Document, root, body, tokenText, cancellationToken));
    }

    private static IParameterSymbol? FindTokenParameter(IMethodSymbol method)
    {
        foreach (var parameter in method.Parameters)
        {
            if (TypeSymbols.IsNamed(
                    TypeSymbols.UnwrapNullable(parameter.Type),
                    "CancellationToken",
                    "System.Threading"))
            {
                return parameter;
            }
        }

        return null;
    }

    private static string ParameterText(
        MethodDeclarationSyntax method,
        IParameterSymbol tokenParameter,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        foreach (var parameter in method.ParameterList.Parameters)
        {
            if (semanticModel.GetDeclaredSymbol(parameter, cancellationToken) is IParameterSymbol declared
                && SymbolEqualityComparer.Default.Equals(declared, tokenParameter))
            {
                return parameter.Identifier.Text;
            }
        }

        return tokenParameter.Name;
    }

    private static bool AllReturnsAcquire(BlockSyntax body)
    {
        foreach (var node in TopLevelNodes(body))
        {
            if (node is ReturnStatementSyntax { Expression: { } expression } returnStatement
                && !IsAcquiringReturn(returnStatement, expression, body))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsAcquiringReturn(
        ReturnStatementSyntax returnStatement,
        ExpressionSyntax expression,
        BlockSyntax body)
    {
        if (expression is BaseObjectCreationExpressionSyntax or AwaitExpressionSyntax)
        {
            return true;
        }

        for (var ancestor = returnStatement.Parent; ancestor is not null && ancestor != body; ancestor = ancestor.Parent)
        {
            if (ancestor is LockStatementSyntax)
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<SyntaxNode> TopLevelNodes(SyntaxNode body)
    {
        return body.DescendantNodes(
            static node => node is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax));
    }

    private static Task<Document> InsertCheckAsync(
        Document document,
        SyntaxNode root,
        BlockSyntax body,
        string tokenText,
        CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        var first = body.Statements[0];
        var statement = SyntaxFactory.ParseStatement($"{tokenText}.ThrowIfCancellationRequested();")
            .WithLeadingTrivia(FixSyntax.TrailingWhitespace(first.GetLeadingTrivia()))
            .WithTrailingTrivia(SyntaxFactory.LineFeed)
            .WithAdditionalAnnotations(Formatter.Annotation);
        var newBody = body.WithStatements(body.Statements.Insert(0, statement));
        return Task.FromResult(document.WithSyntaxRoot(root.ReplaceNode(body, newBody)));
    }
}
