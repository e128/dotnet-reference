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

namespace E128.Analyzers.Performance;

/// <summary>
///     Code fix for E128208: rewrites a reported ContainsKey condition into a TryGetValue call
///     with an out local, and replaces every matching indexer read in the true branch with that
///     local. The fix registers only for a pure key, a pure identifier receiver, and reads that
///     run in the branch itself.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ConcurrentDictionaryTryGetValueCodeFixProvider))]
[Shared]
public sealed class ConcurrentDictionaryTryGetValueCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [ConcurrentDictionaryDoubleLookupAnalyzer.DiagnosticId];

    /// <summary>
    ///     Fix All stays off. Two reported conditions in one member would each declare the same
    ///     out local, and a batch computed from one snapshot emits both declarations.
    /// </summary>
    public override FixAllProvider? GetFixAllProvider()
    {
        return null;
    }

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true)
                is not InvocationExpressionSyntax invocation
            || invocation.Expression is not MemberAccessExpressionSyntax access)
        {
            return;
        }

        var rootAndModel = await FixSyntax.GetRootAndSemanticModelAsync(context.Document, context.CancellationToken).ConfigureAwait(false);
        if (rootAndModel is null)
        {
            return;
        }

        var target = TryResolveTarget(invocation, access, rootAndModel.Value.SemanticModel, context.CancellationToken);
        if (target is null)
        {
            return;
        }

        var reads = CollectReads(target.Value.Body, target.Value.ReceiverSymbol, target.Value.Key, rootAndModel.Value.SemanticModel, context.CancellationToken);
        if (reads.Count is 0)
        {
            return;
        }

        RegisterTryGetValueFix(context, root, diagnostic, invocation, target.Value.Key, target.Value.ValueName, reads);
    }

    private static (StatementSyntax Body, ISymbol ReceiverSymbol, ExpressionSyntax Key, string ValueName)? TryResolveTarget(
        InvocationExpressionSyntax invocation,
        MemberAccessExpressionSyntax access,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (ConcurrentDictionaryDoubleLookupAnalyzer.FindOwningIfStatement(invocation) is not { } ifStatement
            || access.Expression is not IdentifierNameSyntax receiver
            || invocation.ArgumentList.Arguments.Count is not 1
            || semanticModel.GetSymbolInfo(receiver, cancellationToken).Symbol is not { } receiverSymbol)
        {
            return null;
        }

        var key = invocation.ArgumentList.Arguments[0].Expression;
        if (ContainsSideEffect(key)
            || LoopHoistHelper.PickUniqueName([receiver.Identifier.ValueText + "Value"], ifStatement, semanticModel)
                is not { } valueName)
        {
            return null;
        }

        return (ifStatement.Statement, receiverSymbol, key, valueName);
    }

    private static void RegisterTryGetValueFix(
        CodeFixContext context,
        SyntaxNode root,
        Diagnostic diagnostic,
        InvocationExpressionSyntax invocation,
        ExpressionSyntax key,
        string valueName,
        List<ElementAccessExpressionSyntax> reads)
    {
        var targets = new List<SyntaxNode> { invocation };
        var rewritten = new List<SyntaxNode> { BuildTryGetValue(invocation, key, valueName) };

        foreach (var read in reads)
        {
            targets.Add(read);
            rewritten.Add(SyntaxFactory.IdentifierName(valueName).WithTriviaFrom(read));
        }

        var newRoot = root.ReplaceNodes(
            targets,
            (original, _) => rewritten[targets.FindIndex(node => ReferenceEquals(node, original))]);
        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Use TryGetValue",
            nameof(ConcurrentDictionaryTryGetValueCodeFixProvider),
            _ => Task.FromResult(context.Document.WithSyntaxRoot(newRoot)));
    }

    private static List<ElementAccessExpressionSyntax> CollectReads(
        StatementSyntax body,
        ISymbol receiverSymbol,
        ExpressionSyntax key,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var reads = new List<ElementAccessExpressionSyntax>();

        foreach (var elementAccess in body.DescendantNodes().OfType<ElementAccessExpressionSyntax>())
        {
            if (elementAccess.ArgumentList.Arguments.Count is not 1
                || SyntaxWriteChecks.IsWriteTarget(elementAccess))
            {
                continue;
            }

            if (!SymbolEqualityComparer.Default.Equals(
                    semanticModel.GetSymbolInfo(elementAccess.Expression, cancellationToken).Symbol,
                    receiverSymbol))
            {
                continue;
            }

            if (!ConcurrentDictionaryDoubleLookupAnalyzer.KeysMatch(
                    elementAccess.ArgumentList.Arguments[0].Expression,
                    key,
                    semanticModel,
                    cancellationToken))
            {
                continue;
            }

            if (SyntaxBoundary.IsInsideNestedFunction(elementAccess, body))
            {
                return [];
            }

            reads.Add(elementAccess);
        }

        return reads;
    }

    private static bool ContainsSideEffect(ExpressionSyntax expression)
    {
        foreach (var node in expression.DescendantNodesAndSelf())
        {
            if (node is InvocationExpressionSyntax or AssignmentExpressionSyntax)
            {
                return true;
            }

            if (node is PrefixUnaryExpressionSyntax prefix
                && (prefix.IsKind(SyntaxKind.PreIncrementExpression) || prefix.IsKind(SyntaxKind.PreDecrementExpression)))
            {
                return true;
            }

            if (node is PostfixUnaryExpressionSyntax postfix
                && (postfix.IsKind(SyntaxKind.PostIncrementExpression) || postfix.IsKind(SyntaxKind.PostDecrementExpression)))
            {
                return true;
            }
        }

        return false;
    }

    private static InvocationExpressionSyntax BuildTryGetValue(
        InvocationExpressionSyntax containsKey,
        ExpressionSyntax key,
        string valueName)
    {
        var access = (MemberAccessExpressionSyntax)containsKey.Expression;
        var memberAccess = SyntaxFactory.MemberAccessExpression(
            SyntaxKind.SimpleMemberAccessExpression,
            access.Expression.WithoutTrivia(),
            SyntaxFactory.IdentifierName("TryGetValue").WithTriviaFrom(access.Name));

        var outArgument = SyntaxFactory.Argument(
            default,
            SyntaxFactory.Token(SyntaxKind.OutKeyword).WithTrailingTrivia(SyntaxFactory.Space),
            SyntaxFactory.DeclarationExpression(
                SyntaxFactory.IdentifierName("var"),
                SyntaxFactory.SingleVariableDesignation(SyntaxFactory.Identifier(valueName))));

        var arguments = SyntaxFactory.SeparatedList(
            new[] { SyntaxFactory.Argument(key.WithoutTrivia()), outArgument },
            new[] { SyntaxFactory.Token(SyntaxKind.CommaToken).WithTrailingTrivia(SyntaxFactory.Space) });

        return SyntaxFactory.InvocationExpression(
            memberAccess,
            SyntaxFactory.ArgumentList(arguments))
            .WithTriviaFrom(containsKey);
    }
}
