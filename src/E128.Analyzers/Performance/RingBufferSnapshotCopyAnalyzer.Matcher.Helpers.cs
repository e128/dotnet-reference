using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

public sealed partial class RingBufferSnapshotCopyAnalyzer
{
    private sealed partial class Matcher
    {
        private static string Text(ExpressionSyntax expression)
        {
            return expression.WithoutTrivia().ToFullString();
        }

        private static bool IsNumericLiteral(ExpressionSyntax? expression, string value)
        {
            return expression is LiteralExpressionSyntax literal
                   && literal.IsKind(SyntaxKind.NumericLiteralExpression)
                   && string.Equals(literal.Token.ValueText, value, StringComparison.Ordinal);
        }

        private static StatementSyntax GetSingleStatement(StatementSyntax statement)
        {
            return statement is BlockSyntax { Statements.Count: 1 } block
                ? block.Statements[0]
                : statement;
        }

        private static bool TryGetElement(
            ExpressionSyntax expression,
            [NotNullWhen(true)] out IdentifierNameSyntax? receiver,
            [NotNullWhen(true)] out IdentifierNameSyntax? index)
        {
            receiver = null;
            index = null;
            if (expression is not ElementAccessExpressionSyntax access
                || access.Expression is not IdentifierNameSyntax candidate
                || access.ArgumentList.Arguments.Count is not 1
                || access.ArgumentList.Arguments[0].Expression is not IdentifierNameSyntax indexName)
            {
                return false;
            }

            receiver = candidate;
            index = indexName;
            return true;
        }

        private static (LocalDeclarationStatementSyntax Statement, VariableDeclaratorSyntax Declarator)? FindLocalDeclaration(
            BlockSyntax block,
            ForStatementSyntax loop,
            ISymbol symbol,
            SemanticModel model,
            CancellationToken cancellationToken)
        {
            foreach (var statement in block.Statements)
            {
                if (statement == loop)
                {
                    break;
                }

                if (statement is LocalDeclarationStatementSyntax local
                    && FindDeclarator(local, symbol, model, cancellationToken) is { } declarator)
                {
                    return (local, declarator);
                }
            }

            return null;
        }

        private static VariableDeclaratorSyntax? FindDeclarator(
            LocalDeclarationStatementSyntax local,
            ISymbol symbol,
            SemanticModel model,
            CancellationToken cancellationToken)
        {
            foreach (var declarator in local.Declaration.Variables)
            {
                if (SymbolEqualityComparer.Default.Equals(
                        symbol,
                        model.GetDeclaredSymbol(declarator, cancellationToken)))
                {
                    return declarator;
                }
            }

            return null;
        }

        private static bool HasNoWriteBetween(
            BlockSyntax block,
            StatementSyntax start,
            ForStatementSyntax loop,
            ISymbol symbol,
            SemanticModel model,
            CancellationToken cancellationToken,
            AssignmentExpressionSyntax? allowedAssignment = null)
        {
            var started = false;
            foreach (var statement in block.Statements)
            {
                if (statement == start)
                {
                    started = true;
                    continue;
                }

                if (statement == loop)
                {
                    break;
                }

                if (started
                    && StatementWritesSymbol(statement, symbol, model, allowedAssignment, cancellationToken))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool StatementWritesSymbol(
            StatementSyntax statement,
            ISymbol symbol,
            SemanticModel model,
            AssignmentExpressionSyntax? allowedAssignment,
            CancellationToken cancellationToken)
        {
            foreach (var node in statement.DescendantNodesAndSelf())
            {
                if (IsWriteNode(node, symbol, model, allowedAssignment, cancellationToken))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsWriteNode(
            SyntaxNode node,
            ISymbol symbol,
            SemanticModel model,
            AssignmentExpressionSyntax? allowedAssignment,
            CancellationToken cancellationToken)
        {
            if (node is AssignmentExpressionSyntax assignment)
            {
                return IsAssignmentWrite(assignment, symbol, model, allowedAssignment, cancellationToken);
            }

            if (node is PrefixUnaryExpressionSyntax prefix)
            {
                return IsPrefixIncrementWrite(prefix, symbol, model, cancellationToken);
            }

            if (node is PostfixUnaryExpressionSyntax postfix)
            {
                return IsPostfixIncrementWrite(postfix, symbol, model, cancellationToken);
            }

            return node is ArgumentSyntax argument
                   && !argument.RefKindKeyword.IsKind(SyntaxKind.None)
                   && IsSymbol(argument.Expression, symbol, model, cancellationToken);
        }

        private static bool IsAssignmentWrite(
            AssignmentExpressionSyntax assignment,
            ISymbol symbol,
            SemanticModel model,
            AssignmentExpressionSyntax? allowedAssignment,
            CancellationToken cancellationToken)
        {
            return (allowedAssignment is null || assignment != allowedAssignment)
                   && assignment.Left is IdentifierNameSyntax identifier
                   && IsSymbol(identifier, symbol, model, cancellationToken);
        }

        private static bool IsPrefixIncrementWrite(
            PrefixUnaryExpressionSyntax prefix,
            ISymbol symbol,
            SemanticModel model,
            CancellationToken cancellationToken)
        {
            return (prefix.IsKind(SyntaxKind.PreIncrementExpression)
                    || prefix.IsKind(SyntaxKind.PreDecrementExpression))
                   && IsSymbol(prefix.Operand, symbol, model, cancellationToken);
        }

        private static bool IsPostfixIncrementWrite(
            PostfixUnaryExpressionSyntax postfix,
            ISymbol symbol,
            SemanticModel model,
            CancellationToken cancellationToken)
        {
            return (postfix.IsKind(SyntaxKind.PostIncrementExpression)
                    || postfix.IsKind(SyntaxKind.PostDecrementExpression))
                   && IsSymbol(postfix.Operand, symbol, model, cancellationToken);
        }

        private static bool IsSymbol(
            ExpressionSyntax expression,
            ISymbol symbol,
            SemanticModel model,
            CancellationToken cancellationToken)
        {
            return SymbolEqualityComparer.Default.Equals(
                symbol,
                model.GetSymbolInfo(expression, cancellationToken).Symbol);
        }
    }
}
