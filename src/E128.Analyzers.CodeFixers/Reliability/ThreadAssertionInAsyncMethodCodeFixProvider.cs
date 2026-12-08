using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ThreadAssertionInAsyncMethodCodeFixProvider))]
[Shared]
public sealed class ThreadAssertionInAsyncMethodCodeFixProvider : E128CodeFixProviderBase
{
    private const string Title = "Switch to the main thread";

    private const string FactoryPropertyName = "JoinableTaskFactory";

    private const string SwitchMethodName = "SwitchToMainThreadAsync";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [ThreadAssertionInAsyncMethodAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        var invocation = root.FindNode(diagnostic.Location.SourceSpan)
            .FirstAncestorOrSelf<InvocationExpressionSyntax>();
        if (invocation is not { Expression: MemberAccessExpressionSyntax access, Parent: ExpressionStatementSyntax statement }
            || !CanAwaitAt(invocation))
        {
            return;
        }

        var semanticModel = await context.Document
            .GetSemanticModelAsync(context.CancellationToken)
            .ConfigureAwait(false);
        if (semanticModel is null
            || semanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || !ThreadingRuleAssertions.IsThrowIfNotOnUIThread(method)
            || FindFactoryProperty(method.ContainingType) is not { } factory
            || FindSwitchMethods(factory.Type) is not { Length: > 0 } switchMethods)
        {
            return;
        }

        var tokenName = FindSingleCancellationToken(invocation, semanticModel, context.CancellationToken);
        var passToken = tokenName is not null && switchMethods.Any(HasCancellationTokenParameter);

        context.RegisterCodeFix(
            CodeAction.Create(
                Title,
                ct => FixAsync(context.Document, statement, access, passToken ? tokenName : null, ct),
                nameof(ThreadAssertionInAsyncMethodCodeFixProvider)),
            diagnostic);
    }

    private static bool CanAwaitAt(InvocationExpressionSyntax invocation)
    {
        return ThreadingRuleScopes.HasAsyncModifier(ThreadingRuleScopes.FindEnclosingFunction(invocation))
               && !FixSyntax.IsAwaitBlockedAt(invocation);
    }

    private static async Task<Document> FixAsync(
        Document document,
        ExpressionStatementSyntax statement,
        MemberAccessExpressionSyntax access,
        string? tokenName,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var factoryAccess = SyntaxFactory.MemberAccessExpression(
            SyntaxKind.SimpleMemberAccessExpression,
            access.Expression.WithoutTrivia(),
            SyntaxFactory.IdentifierName(FactoryPropertyName));
        var switchAccess = SyntaxFactory.MemberAccessExpression(
            SyntaxKind.SimpleMemberAccessExpression,
            factoryAccess,
            SyntaxFactory.IdentifierName(SwitchMethodName));
        var arguments = tokenName is null
            ? SyntaxFactory.ArgumentList()
            : SyntaxFactory.ArgumentList(
                SyntaxFactory.SingletonSeparatedList(
                    SyntaxFactory.Argument(SyntaxFactory.IdentifierName(tokenName))));

        var awaitExpression = FixSyntax.Await(SyntaxFactory.InvocationExpression(switchAccess, arguments))
            .WithTriviaFrom(statement.Expression);

        return document.WithSyntaxRoot(root.ReplaceNode(statement, statement.WithExpression(awaitExpression)));
    }

    private static IPropertySymbol? FindFactoryProperty(INamedTypeSymbol? type)
    {
        return type?.GetMembers(FactoryPropertyName)
            .OfType<IPropertySymbol>()
            .FirstOrDefault(static property => property.IsStatic
                                               && property.DeclaredAccessibility is Accessibility.Public
                                               && property.GetMethod is not null);
    }

    private static ImmutableArray<IMethodSymbol> FindSwitchMethods(ITypeSymbol type)
    {
        return
        [
            .. type.GetMembers(SwitchMethodName)
                .OfType<IMethodSymbol>()
                .Where(static method => method.DeclaredAccessibility is Accessibility.Public && !method.IsStatic)
        ];
    }

    private static bool HasCancellationTokenParameter(IMethodSymbol method)
    {
        return method.Parameters.Length is 1 && IsCancellationToken(method.Parameters[0].Type);
    }

    private static bool IsCancellationToken(ITypeSymbol type)
    {
        return TypeSymbols.IsNamed(type, "CancellationToken", "System.Threading");
    }

    private static string? FindSingleCancellationToken(
        SyntaxNode node,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var count = 0;
        string? name = null;
        foreach (var ancestor in node.Ancestors())
        {
            if (ancestor is not (BaseMethodDeclarationSyntax
                or LocalFunctionStatementSyntax
                or AnonymousFunctionExpressionSyntax)
                || semanticModel.GetDeclaredSymbol(ancestor, cancellationToken) is not IMethodSymbol function)
            {
                continue;
            }

            foreach (var parameter in function.Parameters)
            {
                if (IsCancellationToken(parameter.Type))
                {
                    count++;
                    name = parameter.Name;
                }
            }
        }

        return count is 1 ? name : null;
    }
}
