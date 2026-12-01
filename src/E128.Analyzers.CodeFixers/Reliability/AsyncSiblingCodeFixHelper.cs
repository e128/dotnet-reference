using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Shared rewrite for every "blocking-call-with-async-sibling" code fix (E128092, E128093,
///     ...): rename the member to its <c lang="csharp">Async</c> sibling, wrap it in <c lang="csharp">await</c>, and promote
///     the containing method to <c lang="csharp">async Task</c>/<c lang="csharp">async Task&lt;T&gt;</c> if needed.
/// </summary>
internal static class AsyncSiblingCodeFixHelper
{
    internal static bool HasFixableEnclosingMethod(SyntaxNode node)
    {
        return node.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault() is { } method
               && node.Ancestors()
                   .TakeWhile(a => a != method)
                   .All(static a => a is not LocalFunctionStatementSyntax
                       and not ConstructorDeclarationSyntax
                       and not ParenthesizedLambdaExpressionSyntax
                       and not SimpleLambdaExpressionSyntax
                       and not AnonymousMethodExpressionSyntax);
    }

    /// <summary>
    ///     Wraps the await in parentheses when the replaced node is the receiver of a member access,
    ///     an element access, an invocation, a conditional access, or a postfix operator. Without
    ///     the parentheses the printed text <c lang="csharp">await t.X</c> binds the await to
    ///     <c lang="csharp">t.X</c>.
    /// </summary>
    internal static ExpressionSyntax ParenthesizeAwaitIfReceiver(
        AwaitExpressionSyntax awaitExpression,
        SyntaxNode replaced)
    {
        var isReceiver = replaced.Parent switch
        {
            MemberAccessExpressionSyntax parent => parent.Expression == replaced,
            ElementAccessExpressionSyntax parent => parent.Expression == replaced,
            InvocationExpressionSyntax parent => parent.Expression == replaced,
            ConditionalAccessExpressionSyntax parent => parent.Expression == replaced,
            PostfixUnaryExpressionSyntax parent => parent.Operand == replaced,
            _ => false
        };

        return isReceiver
            ? SyntaxFactory.ParenthesizedExpression(awaitExpression.WithoutTrivia())
                .WithLeadingTrivia(awaitExpression.GetLeadingTrivia())
                .WithTrailingTrivia(awaitExpression.GetTrailingTrivia())
            : awaitExpression;
    }

    internal static async Task<Document> ApplyFixAsync(
        Document document,
        InvocationExpressionSyntax invocation,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null || invocation.Expression is not MemberAccessExpressionSyntax memberAccess)
        {
            return document;
        }

        var asyncName = memberAccess.Name.Identifier.ValueText + "Async";
        var asyncInvocation = invocation.WithExpression(
            memberAccess.WithName(SyntaxFactory.IdentifierName(asyncName).WithTriviaFrom(memberAccess.Name)));

        var annotation = new SyntaxAnnotation("AwaitInserted");
        var awaitExpression = SyntaxFactory.AwaitExpression(asyncInvocation)
            .WithTriviaFrom(invocation)
            .WithAdditionalAnnotations(annotation);

        var newRoot = root.ReplaceNode(invocation, ParenthesizeAwaitIfReceiver(awaitExpression, invocation));

        if (newRoot.GetAnnotatedNodes(annotation).FirstOrDefault() is not AwaitExpressionSyntax insertedAwait)
        {
            return document.WithSyntaxRoot(newRoot);
        }

        newRoot = FixSyntax.PromoteContainingMethod(newRoot, insertedAwait);
        newRoot = UsingDirectives.AddIfMissing(newRoot, "System.Threading.Tasks");

        return document.WithSyntaxRoot(newRoot);
    }
}
