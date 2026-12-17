using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

internal static class ListLoopGuard
{
    /// <summary>
    ///     Reports whether the loop body can hand control to code that may resize the list through
    ///     another reference: an await, a yield, a call into source code or an overridable member,
    ///     a delegate call, or a source property accessor with a body. A span over the list keeps
    ///     the old buffer after such a resize. A user-defined operator or conversion that resizes
    ///     the list is outside this check.
    /// </summary>
    internal static bool MayRunOtherCode(
        StatementSyntax body,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var node in body.DescendantNodesAndSelf())
        {
            if (NodeMayRunOtherCode(node, model, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool NodeMayRunOtherCode(SyntaxNode node, SemanticModel model, CancellationToken cancellationToken)
    {
        return node switch
        {
            AwaitExpressionSyntax or YieldStatementSyntax => true,
            InvocationExpressionSyntax or BaseObjectCreationExpressionSyntax or IdentifierNameSyntax
                or ElementAccessExpressionSyntax =>
                RunsOtherCode(model.GetSymbolInfo(node, cancellationToken).Symbol, cancellationToken),
            _ => false
        };
    }

    private static bool RunsOtherCode(ISymbol? symbol, CancellationToken cancellationToken)
    {
        return symbol switch
        {
            IMethodSymbol method => method.MethodKind is MethodKind.DelegateInvoke
                                    || HasSourceBody(method, cancellationToken)
                                    || IsOverridable(method),
            IPropertySymbol property => HasSourceBody(property.GetMethod, cancellationToken)
                                        || HasSourceBody(property.SetMethod, cancellationToken)
                                        || IsOverridable(property.GetMethod)
                                        || IsOverridable(property.SetMethod),
            _ => false
        };
    }

    private static bool HasSourceBody(IMethodSymbol? method, CancellationToken cancellationToken)
    {
        if (method is null)
        {
            return false;
        }

        foreach (var reference in method.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax(cancellationToken) is not AccessorDeclarationSyntax { Body: null, ExpressionBody: null })
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsOverridable(IMethodSymbol? method)
    {
        return method is not null
               && !method.IsSealed
               && !method.ContainingType.IsSealed
               && (method.IsVirtual
                   || method.IsAbstract
                   || method.IsOverride
                   || method.ContainingType.TypeKind is TypeKind.Interface);
    }
}
