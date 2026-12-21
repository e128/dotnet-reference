using System;
using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Editing;

namespace E128.Analyzers.Performance;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(LinearLookupInLoopCodeFixProvider))]
[Shared]
public sealed class LinearLookupInLoopCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [LinearLookupInLoopAnalyzer.DiagnosticId];

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];

        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is not InvocationExpressionSyntax invocation
            || invocation.Expression is not MemberAccessExpressionSyntax memberAccess)
        {
            return Task.CompletedTask;
        }

        var methodName = memberAccess.Name.Identifier.ValueText;
        if (!string.Equals(methodName, "Contains", StringComparison.Ordinal)
            && !string.Equals(methodName, "Any", StringComparison.Ordinal))
        {
            return Task.CompletedTask;
        }

        if (memberAccess.Expression is not IdentifierNameSyntax receiver
            || FindEnclosingLoop(invocation) is not { } loopOrLinqNode)
        {
            return Task.CompletedTask;
        }

        var loopStatement = loopOrLinqNode is InvocationExpressionSyntax linqInvocation
            ? FindContainingStatement(linqInvocation)
            : loopOrLinqNode as StatementSyntax;

        if (loopStatement is null || !FixSyntax.IsInStatementList(loopStatement))
        {
            return Task.CompletedTask;
        }

        var receiverName = receiver.Identifier.ValueText;
        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Convert to HashSet<T> for O(1) lookup",
            nameof(LinearLookupInLoopCodeFixProvider),
            ct => ApplyToHashSetFixAsync(context.Document, invocation, memberAccess, receiverName, loopStatement, ct));

        return Task.CompletedTask;
    }

    private static async Task<Document> ApplyToHashSetFixAsync(
        Document document,
        InvocationExpressionSyntax invocation,
        MemberAccessExpressionSyntax memberAccess,
        string receiverName,
        StatementSyntax loopStatement,
        CancellationToken cancellationToken)
    {
        var setVarName = receiverName + "Set";
        var setDeclaration = BuildToHashSetDeclaration(receiverName, setVarName, loopStatement);

        var newReceiver = SyntaxFactory.IdentifierName(setVarName);
        var newMemberAccess = memberAccess.WithExpression(newReceiver);
        var newInvocation = invocation.WithExpression(newMemberAccess);

        var editor = await DocumentEditor.CreateAsync(document, cancellationToken).ConfigureAwait(false);
        editor.InsertBefore(loopStatement, setDeclaration);
        editor.ReplaceNode(invocation, newInvocation);

        var newDocument = editor.GetChangedDocument();
        return await UsingDirectives.EnsureAddedAsync(newDocument, "System.Linq", cancellationToken).ConfigureAwait(false);
    }

    private static LocalDeclarationStatementSyntax BuildToHashSetDeclaration(
        string receiverName,
        string setVarName,
        SyntaxNode loopStatement)
    {
        var toHashSetCall = SyntaxFactory.InvocationExpression(
            SyntaxFactory.MemberAccessExpression(
                SyntaxKind.SimpleMemberAccessExpression,
                SyntaxFactory.IdentifierName(receiverName),
                SyntaxFactory.IdentifierName("ToHashSet")));

        return SyntaxFactory.LocalDeclarationStatement(
                SyntaxFactory.VariableDeclaration(
                        SyntaxFactory.IdentifierName("var"))
                    .WithVariables(
                        SyntaxFactory.SingletonSeparatedList(
                            SyntaxFactory.VariableDeclarator(
                                    SyntaxFactory.Identifier(setVarName))
                                .WithInitializer(
                                    SyntaxFactory.EqualsValueClause(toHashSetCall)))))
            .WithLeadingTrivia(loopStatement.GetLeadingTrivia())
            .WithTrailingTrivia(SyntaxFactory.LineFeed);
    }

    private static SyntaxNode? FindEnclosingLoop(SyntaxNode node)
    {
        for (var current = node.Parent; current is not null; current = current.Parent)
        {
            if (current is ForEachStatementSyntax or ForStatementSyntax or WhileStatementSyntax or DoStatementSyntax)
            {
                return current;
            }

            if (current is LambdaExpressionSyntax
                && current.Parent is ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax linqInvocation } })
            {
                return linqInvocation;
            }

            if (current is MethodDeclarationSyntax or ConstructorDeclarationSyntax)
            {
                return null;
            }
        }

        return null;
    }

    private static StatementSyntax? FindContainingStatement(SyntaxNode node)
    {
        for (var current = node.Parent; current is not null; current = current.Parent)
        {
            if (current is StatementSyntax statement)
            {
                return statement;
            }
        }

        return null;
    }
}
