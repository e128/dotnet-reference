using System;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Security;

/// <summary>
///     Detects the common development-only guards around a node. The guards are
///     <c lang="csharp">IsDevelopment()</c>, <c lang="csharp">IsEnvironment("Development")</c>, a bool named
///     <c lang="csharp">isDevelopment</c> or <c lang="csharp">isDev</c>, a ternary branch, and a
///     <c lang="csharp">ConfigureDevelopment</c> method.
/// </summary>
internal static class DevelopmentGuard
{
    private static readonly string[] DevelopmentNames = ["isdevelopment", "isdev"];

    private const string DevelopmentName = "Development";

    private const string IsDevelopmentMethodName = "IsDevelopment";

    private const string IsEnvironmentMethodName = "IsEnvironment";

    private const string ConfigureDevelopmentMethodName = "ConfigureDevelopment";

    private const string ConfigureDevelopmentServicesMethodName = "ConfigureDevelopmentServices";

    /// <summary>
    ///     Returns true when the node sits in a branch that only runs in Development.
    /// </summary>
    internal static bool IsInside(SyntaxNode node)
    {
        foreach (var ancestor in node.Ancestors())
        {
            if (ancestor is IfStatementSyntax ifStatement && IsInsideIf(node, ifStatement))
            {
                return true;
            }

            if (ancestor is ConditionalExpressionSyntax conditional && IsInsideConditional(node, conditional))
            {
                return true;
            }

            if (ancestor is MethodDeclarationSyntax method && IsDevelopmentMethod(method))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsInsideIf(SyntaxNode node, IfStatementSyntax ifStatement)
    {
        if (ifStatement.Statement.Span.Contains(node.Span) && IsDevelopmentCondition(ifStatement.Condition))
        {
            return true;
        }

        return ifStatement.Else is { Statement: { } elseStatement }
               && elseStatement.Span.Contains(node.Span)
               && IsNotDevelopmentCondition(ifStatement.Condition);
    }

    private static bool IsInsideConditional(SyntaxNode node, ConditionalExpressionSyntax conditional)
    {
        if (conditional.WhenTrue.Span.Contains(node.Span) && IsDevelopmentCondition(conditional.Condition))
        {
            return true;
        }

        return conditional.WhenFalse.Span.Contains(node.Span)
               && IsNotDevelopmentCondition(conditional.Condition);
    }

    private static bool IsDevelopmentMethod(MethodDeclarationSyntax method)
    {
        return string.Equals(method.Identifier.ValueText, ConfigureDevelopmentMethodName, StringComparison.Ordinal)
               || string.Equals(
                   method.Identifier.ValueText,
                   ConfigureDevelopmentServicesMethodName,
                   StringComparison.Ordinal);
    }

    private static bool IsDevelopmentCondition(ExpressionSyntax expression)
    {
        switch (Unwrap(expression))
        {
            case InvocationExpressionSyntax invocation:
                return IsDevelopmentCall(invocation) || IsDevelopmentEnvironmentCall(invocation);

            case IdentifierNameSyntax identifier:
                return IsDevelopmentName(identifier.Identifier.ValueText);

            case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.LogicalAndExpression):
                return IsDevelopmentCondition(binary.Left) || IsDevelopmentCondition(binary.Right);

            case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.LogicalOrExpression):
                return IsDevelopmentCondition(binary.Left) && IsDevelopmentCondition(binary.Right);

            default:
                return false;
        }
    }

    private static bool IsDevelopmentName(string name)
    {
        foreach (var developmentName in DevelopmentNames)
        {
            if (string.Equals(name, developmentName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsNotDevelopmentCondition(ExpressionSyntax expression)
    {
        return Unwrap(expression) is PrefixUnaryExpressionSyntax prefix
               && prefix.IsKind(SyntaxKind.LogicalNotExpression)
               && IsDevelopmentCondition(prefix.Operand);
    }

    private static bool IsDevelopmentCall(InvocationExpressionSyntax invocation)
    {
        return invocation.Expression is MemberAccessExpressionSyntax member
               && string.Equals(member.Name.Identifier.ValueText, IsDevelopmentMethodName, StringComparison.Ordinal);
    }

    private static bool IsDevelopmentEnvironmentCall(InvocationExpressionSyntax invocation)
    {
        return invocation.Expression is MemberAccessExpressionSyntax member
               && string.Equals(member.Name.Identifier.ValueText, IsEnvironmentMethodName, StringComparison.Ordinal)
               && invocation.ArgumentList.Arguments.Count is 1
               && invocation.ArgumentList.Arguments[0].Expression is LiteralExpressionSyntax literal
               && literal.IsKind(SyntaxKind.StringLiteralExpression)
               && string.Equals(literal.Token.ValueText, DevelopmentName, StringComparison.Ordinal);
    }

    private static ExpressionSyntax Unwrap(ExpressionSyntax expression)
    {
        var current = expression;

        while (current is ParenthesizedExpressionSyntax parenthesized)
        {
            current = parenthesized.Expression;
        }

        return current;
    }
}
