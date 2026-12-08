using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Code fix for E128304. Adds <c lang="csharp">await</c> to a discarded switch statement. The
///     fix applies only inside a method, local function, or anonymous function that is already
///     <c lang="csharp">async</c>. A synchronous context needs a signature change or a
///     <c lang="csharp">JoinableTaskFactory.Run</c> wrapper, which needs a human decision.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(UnawaitedSwitchToMainThreadCodeFixProvider))]
[Shared]
public sealed class UnawaitedSwitchToMainThreadCodeFixProvider : E128CodeFixProviderBase
{
    private const string Title = "Await the switch to the main thread";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [UnawaitedSwitchToMainThreadAnalyzer.DiagnosticId];

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        RegisterNodeFix<SimpleNameSyntax>(
            context,
            root,
            Title,
            nameof(UnawaitedSwitchToMainThreadCodeFixProvider),
            static name => TryGetStatementInvocation(name) is not null,
            (name, ct) => ApplyFixAsync(context.Document, name, ct));

        return Task.CompletedTask;
    }

    private static InvocationExpressionSyntax? TryGetStatementInvocation(SimpleNameSyntax name)
    {
        var invocation = name.Parent switch
        {
            MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax parent } access when access.Name == name => parent,
            InvocationExpressionSyntax parent when parent.Expression == name => parent,
            _ => null,
        };

        if (invocation?.Parent is not ExpressionStatementSyntax)
        {
            return null;
        }

        return IsInsideAsyncFunction(invocation) && !FixSyntax.IsAwaitBlockedAt(invocation) ? invocation : null;
    }

    private static bool IsInsideAsyncFunction(SyntaxNode node)
    {
        foreach (var ancestor in node.Ancestors())
        {
            var isAsync = ancestor switch
            {
                AnonymousFunctionExpressionSyntax anonymous => AnonymousFunctions.HasAsyncModifier(anonymous),
                LocalFunctionStatementSyntax localFunction => localFunction.Modifiers.Any(SyntaxKind.AsyncKeyword),
                MethodDeclarationSyntax method => method.Modifiers.Any(SyntaxKind.AsyncKeyword),
                BaseMethodDeclarationSyntax or AccessorDeclarationSyntax or BasePropertyDeclarationSyntax => false,
                _ => (bool?)null,
            };
            if (isAsync is { } value)
            {
                return value;
            }
        }

        return false;
    }

    private static async Task<Document> ApplyFixAsync(
        Document document,
        SimpleNameSyntax name,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null || TryGetStatementInvocation(name) is not { } invocation)
        {
            return document;
        }

        var awaited = FixSyntax.Await(invocation.WithoutTrivia()).WithTriviaFrom(invocation);

        return document.WithSyntaxRoot(root.ReplaceNode(invocation, awaited));
    }
}
