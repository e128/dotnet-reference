using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Function-boundary queries shared by the E128310 through E128318 rules. The nearest enclosing
///     method, constructor, local function, lambda, or anonymous method decides the context of a call.
/// </summary>
internal static class ThreadingRuleScopes
{
    internal static SyntaxNode? FindEnclosingFunction(SyntaxNode node)
    {
        foreach (var ancestor in node.Ancestors())
        {
            if (ancestor is BaseMethodDeclarationSyntax
                or AccessorDeclarationSyntax
                or LocalFunctionStatementSyntax
                or AnonymousFunctionExpressionSyntax)
            {
                return ancestor;
            }
        }

        return null;
    }

    internal static bool HasAsyncModifier(SyntaxNode? function)
    {
        return function switch
        {
            MethodDeclarationSyntax method => method.Modifiers.Any(SyntaxKind.AsyncKeyword),
            LocalFunctionStatementSyntax local => local.Modifiers.Any(SyntaxKind.AsyncKeyword),
            AnonymousFunctionExpressionSyntax anonymous => AnonymousFunctions.HasAsyncModifier(anonymous),
            _ => false,
        };
    }

    internal static bool ReturnsTask(
        SyntaxNode? function,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        switch (function)
        {
            case MethodDeclarationSyntax or LocalFunctionStatementSyntax:
                return semanticModel.GetDeclaredSymbol(function, cancellationToken) is IMethodSymbol method
                       && ThreadingRuleSymbols.IsTaskReturning(method.ReturnType);
            case AnonymousFunctionExpressionSyntax anonymous:
                return semanticModel.GetTypeInfo(anonymous, cancellationToken).ConvertedType
                           is INamedTypeSymbol { TypeKind: TypeKind.Delegate } delegateType
                       && delegateType.DelegateInvokeMethod is { } invoke
                       && ThreadingRuleSymbols.IsTaskReturning(invoke.ReturnType);
            default:
                return false;
        }
    }

    internal static bool IsAsyncOrTaskReturning(
        SyntaxNode node,
        SemanticModel semanticModel,
        CancellationToken cancellationToken,
        out bool hasAsyncModifier)
    {
        var function = FindEnclosingFunction(node);
        hasAsyncModifier = HasAsyncModifier(function);
        return hasAsyncModifier || ReturnsTask(function, semanticModel, cancellationToken);
    }
}
