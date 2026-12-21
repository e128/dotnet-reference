using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(SyncCallInAsyncContextCodeFixProvider))]
[Shared]
public sealed class SyncCallInAsyncContextCodeFixProvider : E128CodeFixProviderBase
{
    private const string Title = "Await the async sibling";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [SyncCallInAsyncContextAnalyzer.DiagnosticId];

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        if (!context.Diagnostics[0].Properties.ContainsKey(SyncCallInAsyncContextAnalyzer.SiblingPropertyName))
        {
            return Task.CompletedTask;
        }

        RegisterNodeFix<InvocationExpressionSyntax>(
            context,
            root,
            Title,
            nameof(SyncCallInAsyncContextCodeFixProvider),
            static invocation => IsRenameable(invocation.Expression)
                                 && ThreadingRuleScopes.FindEnclosingFunction(invocation) is MethodDeclarationSyntax method
                                 && method.Modifiers.Any(SyntaxKind.AsyncKeyword)
                                 && FixSyntax.CanAwaitAt(invocation),
            (invocation, ct) => FixAsync(context.Document, invocation, ct),
            getInnermostNodeForTie: true);

        return Task.CompletedTask;
    }

    private static bool IsRenameable(ExpressionSyntax callee)
    {
        return callee is SimpleNameSyntax or MemberAccessExpressionSyntax { Name: SimpleNameSyntax };
    }

    private static async Task<Document> FixAsync(
        Document document,
        InvocationExpressionSyntax invocation,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var asyncInvocation = invocation.WithExpression(Rename(invocation.Expression)).WithoutTrivia();
        var awaitExpression = FixSyntax.Await(asyncInvocation).WithTriviaFrom(invocation);

        return document.WithSyntaxRoot(
            root.ReplaceNode(invocation, FixSyntax.WrapAwaitReceiver(awaitExpression, invocation)));
    }

    private static ExpressionSyntax Rename(ExpressionSyntax callee)
    {
        return callee switch
        {
            SimpleNameSyntax name => RenameName(name),
            MemberAccessExpressionSyntax access => access.WithName(RenameName(access.Name)),
            _ => callee,
        };
    }

    private static SimpleNameSyntax RenameName(SimpleNameSyntax name)
    {
        var identifier = SyntaxFactory.Identifier(name.Identifier.ValueText + "Async")
            .WithTriviaFrom(name.Identifier);
        return name.WithIdentifier(identifier);
    }
}
