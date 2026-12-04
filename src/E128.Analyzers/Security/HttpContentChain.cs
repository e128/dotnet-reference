using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Security;

/// <summary>
///     The content-chain receiver root shared by E128227 and its code fix, so the analyzer's
///     bound check and the fix's inserted bound stay tied to the same chain.
/// </summary>
internal static class HttpContentChain
{
    /// <summary>
    ///     Returns the identifier text of the leftmost receiver of an expression, so a bound and a
    ///     read can be tied to the same content chain. An expression without a plain receiver root,
    ///     such as a method call chain, returns the empty string and matches nothing.
    /// </summary>
    internal static string RootName(ExpressionSyntax? expression)
    {
        var current = expression;
        while (true)
        {
            switch (current)
            {
                case MemberAccessExpressionSyntax member:
                    current = member.Expression;
                    continue;

                case ConditionalAccessExpressionSyntax conditional:
                    current = conditional.Expression;
                    continue;

                case ParenthesizedExpressionSyntax parenthesized:
                    current = parenthesized.Expression;
                    continue;

                case PostfixUnaryExpressionSyntax postfix when postfix.IsKind(SyntaxKind.SuppressNullableWarningExpression):
                    current = postfix.Operand;
                    continue;

                case IdentifierNameSyntax identifier:
                    return identifier.Identifier.ValueText;

                case ThisExpressionSyntax:
                    return "this";

                default:
                    return string.Empty;
            }
        }
    }
}
