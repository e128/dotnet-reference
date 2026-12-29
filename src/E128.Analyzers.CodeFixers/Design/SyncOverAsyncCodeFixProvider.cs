using System;
using System.Collections.Immutable;
using System.Composition;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Design;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(SyncOverAsyncCodeFixProvider))]
[Shared]
public sealed class SyncOverAsyncCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [SyncOverAsyncAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        var node = root.FindNode(diagnostic.Location.SourceSpan);

        if (!IsInOrdinaryMethod(node)
            || FixSyntax.IsAwaitBlockedAt(node)
            || !TryGetAwaitTarget(node, out var nodeToReplace, out var taskExpression))
        {
            return;
        }

        var method = node.FirstAncestorOrSelf<MethodDeclarationSyntax>();
        if (method is null || !method.Modifiers.Any(SyntaxKind.AsyncKeyword))
        {
            var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
            if (method is null || semanticModel is null || !CanPromote(method, semanticModel, context.CancellationToken))
            {
                return;
            }
        }

        CodeFixRegistration.Register(context, diagnostic, "Replace with await", nameof(SyncOverAsyncCodeFixProvider), ct => ApplyFixAsync(context.Document, nodeToReplace, taskExpression, ct));
    }

    private static bool CanPromote(MethodDeclarationSyntax method, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return HasPromotableShape(method)
            && semanticModel.GetDeclaredSymbol(method, cancellationToken) is IMethodSymbol symbol
            && !TaskTypes.IsTaskOrValueTask(symbol.ReturnType)
            && !InterfaceMembers.Implements(symbol);
    }

    private static bool HasPromotableShape(MethodDeclarationSyntax method)
    {
        if (method.Modifiers.Any(SyntaxKind.OverrideKeyword)
            || method.ExplicitInterfaceSpecifier is not null
            || method.ReturnType is RefTypeSyntax
            || HasByRefParameter(method)
            || ContainsYield(method))
        {
            return false;
        }

        var returnTypeText = method.ReturnType.ToString();
        return !returnTypeText.StartsWith("Task", StringComparison.Ordinal)
            && !returnTypeText.StartsWith("ValueTask", StringComparison.Ordinal);
    }

    private static bool HasByRefParameter(MethodDeclarationSyntax method)
    {
        foreach (var parameter in method.ParameterList.Parameters)
        {
            foreach (var modifier in parameter.Modifiers)
            {
                if (modifier.Kind() is SyntaxKind.RefKeyword or SyntaxKind.OutKeyword or SyntaxKind.InKeyword)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool ContainsYield(MethodDeclarationSyntax method)
    {
        return method.DescendantNodes(descendIntoChildren: static child =>
                child is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax))
            .OfType<YieldStatementSyntax>()
            .Any();
    }

    private static async Task<Document> ApplyFixAsync(
        Document document,
        SyntaxNode nodeToReplace,
        ExpressionSyntax taskExpression,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var annotation = new SyntaxAnnotation("AwaitInserted");
        var awaitExpression = FixSyntax.Await(taskExpression)
            .WithTriviaFrom(nodeToReplace)
            .WithAdditionalAnnotations(annotation);

        var newRoot = root.ReplaceNode(
            nodeToReplace,
            FixSyntax.WrapAwaitReceiver(awaitExpression, nodeToReplace));

        if (newRoot.GetAnnotatedNodes(annotation).FirstOrDefault() is not AwaitExpressionSyntax insertedAwait)
        {
            return document.WithSyntaxRoot(newRoot);
        }

        newRoot = FixSyntax.PromoteContainingMethod(newRoot, insertedAwait);
        newRoot = UsingDirectives.AddIfMissing(newRoot, "System.Threading.Tasks");

        return document.WithSyntaxRoot(newRoot);
    }

    private static bool IsInOrdinaryMethod(SyntaxNode node)
    {
        foreach (var ancestor in node.Ancestors())
        {
            if (ancestor is AnonymousFunctionExpressionSyntax
                or LocalFunctionStatementSyntax
                or AccessorDeclarationSyntax
                or PropertyDeclarationSyntax
                or IndexerDeclarationSyntax)
            {
                return false;
            }

            if (ancestor is MethodDeclarationSyntax)
            {
                return true;
            }

            if (ancestor is BaseTypeDeclarationSyntax)
            {
                return false;
            }
        }

        return false;
    }

    private static bool TryGetAwaitTarget(
        SyntaxNode diagnosticNode,
        out SyntaxNode nodeToReplace,
        [NotNullWhen(true)] out ExpressionSyntax? taskExpression)
    {
        nodeToReplace = diagnosticNode;
        taskExpression = null;

        if (diagnosticNode is MemberAccessExpressionSyntax memberAccess
            && string.Equals(memberAccess.Name.Identifier.ValueText, "Result", StringComparison.Ordinal))
        {
            taskExpression = memberAccess.Expression;
            nodeToReplace = memberAccess;
            return true;
        }

        if (diagnosticNode is not IdentifierNameSyntax getAwaiterName
            || !string.Equals(getAwaiterName.Identifier.ValueText, "GetAwaiter", StringComparison.Ordinal)
            || diagnosticNode.Parent is not MemberAccessExpressionSyntax getAwaiterAccess
            || getAwaiterAccess.Parent is not InvocationExpressionSyntax getAwaiterInvocation
            || getAwaiterInvocation.Parent is not MemberAccessExpressionSyntax getResultAccess
            || !string.Equals(getResultAccess.Name.Identifier.ValueText, "GetResult", StringComparison.Ordinal)
            || getResultAccess.Parent is not InvocationExpressionSyntax getResultInvocation)
        {
            return false;
        }

        taskExpression = getAwaiterAccess.Expression;
        nodeToReplace = getResultInvocation;
        return true;
    }

}
