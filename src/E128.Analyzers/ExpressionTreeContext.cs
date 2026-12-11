using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers;

/// <summary>
///     Detects syntax that a language-integrated query compiles to an expression tree. A lambda that
///     converts to <c lang="csharp">System.Linq.Expressions.Expression&lt;T&gt;</c> and a query clause
///     whose method takes that type both count.
/// </summary>
internal static class ExpressionTreeContext
{
    internal static bool IsInExpressionTree(SyntaxNode node, SemanticModel model, CancellationToken cancellationToken)
    {
        return IsInExpressionTree(
            node,
            model,
            model.Compilation.GetTypeByMetadataName("System.Linq.Expressions.Expression`1"),
            cancellationToken);
    }

    internal static bool IsInExpressionTree(
        SyntaxNode node,
        SemanticModel model,
        INamedTypeSymbol? expressionType,
        CancellationToken cancellationToken)
    {
        if (expressionType is null)
        {
            return false;
        }

        foreach (var ancestor in node.Ancestors())
        {
            if (ancestor is AnonymousFunctionExpressionSyntax lambda)
            {
                if (SymbolEqualityComparer.Default.Equals(
                        model.GetTypeInfo(lambda, cancellationToken).ConvertedType?.OriginalDefinition,
                        expressionType))
                {
                    return true;
                }
            }
            else if (IsExpressionQueryClause(ancestor, expressionType, model, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsExpressionQueryClause(
        SyntaxNode node,
        INamedTypeSymbol expressionType,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (node is SelectOrGroupClauseSyntax selectOrGroup)
        {
            return TakesExpression(model.GetSymbolInfo(selectOrGroup, cancellationToken), expressionType);
        }

        if (node is OrderByClauseSyntax orderBy)
        {
            foreach (var ordering in orderBy.Orderings)
            {
                if (TakesExpression(model.GetSymbolInfo(ordering, cancellationToken), expressionType))
                {
                    return true;
                }
            }

            return false;
        }

        return node is QueryClauseSyntax clause
               && TakesExpression(model.GetQueryClauseInfo(clause, cancellationToken).OperationInfo, expressionType);
    }

    private static bool TakesExpression(SymbolInfo info, INamedTypeSymbol expressionType)
    {
        return info.Symbol is IMethodSymbol method
               && method.Parameters.Any(parameter => SymbolEqualityComparer.Default.Equals(
                   parameter.Type.OriginalDefinition,
                   expressionType));
    }
}
