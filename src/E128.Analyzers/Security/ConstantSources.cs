using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Security;

/// <summary>
///     Classifies the expressions that carry a constant secret or a constant byte sequence.
/// </summary>
internal static class ConstantSources
{
    internal static ConstantSourceKind Classify(
        ExpressionSyntax expression,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        expression = ExpressionUnwrapper.ParenthesesAndCasts(expression);

        switch (expression)
        {
            case LiteralExpressionSyntax literal
                when literal.IsKind(SyntaxKind.StringLiteralExpression)
                     || literal.IsKind(SyntaxKind.Utf8StringLiteralExpression):
                return ConstantSourceKind.Literal;

            case InvocationExpressionSyntax invocation
                when IsFromBase64(invocation, semanticModel, cancellationToken):
                return ConstantSourceKind.Literal;

            case ArrayCreationExpressionSyntax creation:
                return IsConstantArray(creation);

            case ImplicitArrayCreationExpressionSyntax implicitCreation:
                return IsConstantInitializer(implicitCreation.Initializer)
                    ? ConstantSourceKind.ByteArray
                    : ConstantSourceKind.None;

            case IdentifierNameSyntax or MemberAccessExpressionSyntax:
                return IsStaticConstantStorage(expression, semanticModel, cancellationToken)
                    ? ConstantSourceKind.StaticStorage
                    : ConstantSourceKind.None;

            default:
                return ConstantSourceKind.None;
        }
    }

    private static ConstantSourceKind IsConstantArray(ArrayCreationExpressionSyntax creation)
    {
        if (creation.Initializer is { } initializer)
        {
            return IsConstantInitializer(initializer)
                ? ConstantSourceKind.ByteArray
                : ConstantSourceKind.None;
        }

        return creation.Type.RankSpecifiers.Count > 0
            ? ConstantSourceKind.ByteArray
            : ConstantSourceKind.None;
    }

    private static bool IsConstantInitializer(InitializerExpressionSyntax? initializer)
    {
        if (initializer is null)
        {
            return false;
        }

        foreach (var expression in initializer.Expressions)
        {
            if (expression is not LiteralExpressionSyntax)
            {
                return false;
            }
        }

        return initializer.Expressions.Count > 0;
    }

    private static bool IsStaticConstantStorage(
        ExpressionSyntax expression,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (semanticModel.GetSymbolInfo(expression, cancellationToken).Symbol
            is not IFieldSymbol { IsStatic: true, IsReadOnly: true } field)
        {
            return false;
        }

        foreach (var reference in field.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax(cancellationToken) is VariableDeclaratorSyntax { Initializer.Value: var value }
                && value is LiteralExpressionSyntax or ArrayCreationExpressionSyntax or ImplicitArrayCreationExpressionSyntax)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsFromBase64(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (invocation.ArgumentList.Arguments.Count is not 1
            || invocation.ArgumentList.Arguments[0].Expression is not LiteralExpressionSyntax literal
            || !literal.IsKind(SyntaxKind.StringLiteralExpression))
        {
            return false;
        }

        return semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol is IMethodSymbol method
               && string.Equals(method.Name, "FromBase64String", System.StringComparison.Ordinal)
               && TypeSymbols.IsNamed(method.ContainingType, "Convert", "System");
    }
}
