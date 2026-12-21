using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Code fix for E128369: rewrites an expression-statement call inside an async method to
///     <c lang="csharp">await NameAsync(...)</c> with the same arguments. The fix declines when the
///     call is not a whole statement, the enclosing member is not an async method, or the async
///     sibling does not return Task or Task of T.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(AsyncLambdaAtSyncOverloadCodeFixProvider))]
[Shared]
public sealed class AsyncLambdaAtSyncOverloadCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [AsyncLambdaAtSyncOverloadAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];

        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is not InvocationExpressionSyntax invocation
            || invocation.Parent is not ExpressionStatementSyntax
            || !FixSyntax.CanAwaitAt(invocation)
            || GetSimpleName(invocation.Expression) is not { } name)
        {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (semanticModel is null
            || semanticModel.GetOperation(invocation, context.CancellationToken) is not IInvocationOperation operation
            || !HasAsyncLambdaOverload(semanticModel, invocation, operation))
        {
            return;
        }

        var asyncName = name.Identifier.ValueText + "Async";
        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Call the async overload and await it",
            nameof(AsyncLambdaAtSyncOverloadCodeFixProvider),
            ct => AwaitAsyncOverloadAsync(context.Document, invocation, asyncName, ct));
    }

    private static SimpleNameSyntax? GetSimpleName(ExpressionSyntax expression)
    {
        return expression switch
        {
            SimpleNameSyntax simple => simple,
            MemberAccessExpressionSyntax { Name: { } member } => member,
            _ => null,
        };
    }

    private static bool HasAsyncLambdaOverload(
        SemanticModel semanticModel,
        InvocationExpressionSyntax invocation,
        IInvocationOperation operation)
    {
        foreach (var argument in invocation.ArgumentList.Arguments)
        {
            if (argument.Expression is not AnonymousFunctionExpressionSyntax function
                || function.AsyncKeyword.IsKind(SyntaxKind.None))
            {
                continue;
            }

            foreach (var argumentOperation in operation.Arguments)
            {
                if (argumentOperation.Parameter is not { } parameter
                    || (argumentOperation.Syntax != argument && argumentOperation.Value.Syntax != function))
                {
                    continue;
                }

                var sibling = AsyncLambdaAtSyncOverloadAnalyzer.FindAsyncSibling(
                    semanticModel,
                    invocation.SpanStart,
                    operation.TargetMethod,
                    parameter);

                return sibling is not null && ReturnsTask(sibling.ReturnType);
            }
        }

        return false;
    }

    private static bool ReturnsTask(ITypeSymbol returnType)
    {
        return TypeSymbols.IsNamed(returnType, "Task", "System.Threading.Tasks");
    }

    private static async Task<Document> AwaitAsyncOverloadAsync(
        Document document,
        InvocationExpressionSyntax invocation,
        string asyncName,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null || GetSimpleName(invocation.Expression) is not { } name)
        {
            return document;
        }

        var newName = name.WithIdentifier(SyntaxFactory.Identifier(asyncName));
        ExpressionSyntax newExpression = invocation.Expression is MemberAccessExpressionSyntax memberAccess
            ? memberAccess.WithName(newName)
            : newName.WithTriviaFrom(name);

        var newInvocation = invocation
            .WithExpression(newExpression)
            .WithoutLeadingTrivia();

        var awaitKeyword = SyntaxFactory.Token(SyntaxKind.AwaitKeyword)
            .WithLeadingTrivia(invocation.GetLeadingTrivia())
            .WithTrailingTrivia(SyntaxFactory.Space);

        var awaited = FixSyntax.WrapAwaitReceiver(
            FixSyntax.Await(newInvocation).WithAwaitKeyword(awaitKeyword),
            invocation);

        return document.WithSyntaxRoot(root.ReplaceNode(invocation, awaited));
    }
}
