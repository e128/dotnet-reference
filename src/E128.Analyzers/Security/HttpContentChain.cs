using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Security;

/// <summary>
///     The receiver path helpers shared by E128227 and its code fix, so the analyzer's bound
///     matching and the fix's receiver check use the same chain identity.
/// </summary>
internal static class HttpContentChain
{
    /// <summary>
    ///     Returns the member path of the receiver of a read call. An expression without a plain
    ///     receiver path returns the empty string and matches nothing.
    /// </summary>
    internal static string ReadReceiver(ExpressionSyntax callExpression)
    {
        return callExpression is MemberAccessExpressionSyntax member
            ? MemberPath(member.Expression)
            : string.Empty;
    }

    /// <summary>
    ///     Returns the dotted member path of the expression. An expression without a plain member
    ///     path returns the empty string and matches nothing.
    /// </summary>
    internal static string MemberPath(ExpressionSyntax? expression)
    {
        var names = new Stack<string>();
        var current = expression;

        while (current is not null)
        {
            switch (current)
            {
                case IdentifierNameSyntax identifier:
                    return JoinPath(identifier.Identifier.ValueText, names);
                case ThisExpressionSyntax:
                    return JoinPath("this", names);
                case MemberAccessExpressionSyntax member when member.IsKind(SyntaxKind.SimpleMemberAccessExpression):
                    names.Push(member.Name.Identifier.ValueText);
                    current = member.Expression;
                    break;
                case ConditionalAccessExpressionSyntax conditional:
                    current = conditional.Expression;
                    break;
                case ParenthesizedExpressionSyntax parenthesized:
                    current = parenthesized.Expression;
                    break;
                case PostfixUnaryExpressionSyntax postfix when postfix.IsKind(SyntaxKind.SuppressNullableWarningExpression):
                    current = postfix.Operand;
                    break;
                default:
                    return string.Empty;
            }
        }

        return string.Empty;
    }

    private static string JoinPath(string basePath, Stack<string> names)
    {
        var path = basePath;
        while (names.Count > 0)
        {
            var name = names.Pop();
            path = path.Length is 0 ? name : path + "." + name;
        }

        return path;
    }
}
