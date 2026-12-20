using System;
using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

public sealed partial class ManualSpanSumAnalyzer
{
    /// <summary>
    ///     Matches a foreach loop whose whole body reduces the element into a local. The analyzer and
    ///     the fix provider call this one helper.
    /// </summary>
    internal static bool TryMatchLoop(
        ForEachStatementSyntax loop,
        out SpanOperation operation,
        out string accumulatorName)
    {
        operation = SpanOperation.Sum;
        accumulatorName = string.Empty;
        var valueName = loop.Identifier.ValueText;

        if (TryMatchSum(loop.Statement, valueName, out accumulatorName))
        {
            return true;
        }

        if (TryMatchMinOrMax(loop.Statement, valueName, out operation, out accumulatorName))
        {
            return true;
        }

        if (TryMatchAverage(loop.Statement, valueName, loop.Expression, out accumulatorName))
        {
            operation = SpanOperation.Average;
            return true;
        }

        operation = SpanOperation.Sum;
        return false;
    }

    private static bool TryMatchSum(StatementSyntax statement, string valueName, out string accumulatorName)
    {
        accumulatorName = string.Empty;
        statement = UnwrapSingleStatement(statement);

        if (statement is not ExpressionStatementSyntax expression)
        {
            return false;
        }

        if (expression.Expression is not AssignmentExpressionSyntax add)
        {
            return false;
        }

        if (!add.IsKind(SyntaxKind.AddAssignmentExpression))
        {
            return false;
        }

        if (add.Left is not IdentifierNameSyntax accumulator || add.Right is not IdentifierNameSyntax value)
        {
            return false;
        }

        if (!string.Equals(value.Identifier.ValueText, valueName, StringComparison.Ordinal))
        {
            return false;
        }

        accumulatorName = accumulator.Identifier.ValueText;
        return true;
    }

    private static bool TryMatchAverage(
        StatementSyntax statement,
        string valueName,
        ExpressionSyntax source,
        out string accumulatorName)
    {
        accumulatorName = string.Empty;

        if (!TryGetAddAssignment(statement, out var add))
        {
            return false;
        }

        if (add.Left is not IdentifierNameSyntax accumulator)
        {
            return false;
        }

        if (add.Right is not BinaryExpressionSyntax division)
        {
            return false;
        }

        if (!division.IsKind(SyntaxKind.DivideExpression) || !IsValueOperand(division.Left, valueName))
        {
            return false;
        }

        if (!IsSourceLength(division.Right, source))
        {
            return false;
        }

        accumulatorName = accumulator.Identifier.ValueText;
        return true;
    }

    private static bool TryGetAddAssignment(
        StatementSyntax statement,
        [NotNullWhen(true)] out AssignmentExpressionSyntax? add)
    {
        add = null;
        statement = UnwrapSingleStatement(statement);

        if (statement is not ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax expression })
        {
            return false;
        }

        if (!expression.IsKind(SyntaxKind.AddAssignmentExpression))
        {
            return false;
        }

        add = expression;
        return true;
    }

    private static bool IsSourceLength(ExpressionSyntax expression, ExpressionSyntax source)
    {
        return expression is MemberAccessExpressionSyntax length
               && string.Equals(length.Name.Identifier.ValueText, "Length", StringComparison.Ordinal)
               && SyntaxFactory.AreEquivalent(length.Expression, source);
    }

    private static bool TryMatchMinOrMax(
        StatementSyntax statement,
        string valueName,
        out SpanOperation operation,
        out string accumulatorName)
    {
        operation = SpanOperation.Sum;
        accumulatorName = string.Empty;
        statement = UnwrapSingleStatement(statement);

        if (statement is not IfStatementSyntax { Else: null } conditional)
        {
            return false;
        }

        if (conditional.Condition is not BinaryExpressionSyntax comparison
            || comparison.Right is not IdentifierNameSyntax comparedAccumulator)
        {
            return false;
        }

        if (!IsValueOperand(comparison.Left, valueName) || !TryGetOperation(comparison, out operation))
        {
            return false;
        }

        if (!TryGetAssignment(conditional.Statement, out var writtenAccumulator, out var writtenValue))
        {
            return false;
        }

        if (!string.Equals(writtenAccumulator, comparedAccumulator.Identifier.ValueText, StringComparison.Ordinal)
            || !string.Equals(writtenValue, valueName, StringComparison.Ordinal))
        {
            return false;
        }

        accumulatorName = comparedAccumulator.Identifier.ValueText;
        return true;
    }

    private static StatementSyntax UnwrapSingleStatement(StatementSyntax statement)
    {
        return statement is BlockSyntax { Statements.Count: 1 } block ? block.Statements[0] : statement;
    }

    private static bool IsValueOperand(ExpressionSyntax expression, string valueName)
    {
        return expression is IdentifierNameSyntax identifier
               && string.Equals(identifier.Identifier.ValueText, valueName, StringComparison.Ordinal);
    }

    private static bool TryGetOperation(BinaryExpressionSyntax comparison, out SpanOperation operation)
    {
        if (comparison.IsKind(SyntaxKind.GreaterThanExpression))
        {
            operation = SpanOperation.Max;
            return true;
        }

        if (comparison.IsKind(SyntaxKind.LessThanExpression))
        {
            operation = SpanOperation.Min;
            return true;
        }

        operation = SpanOperation.Sum;
        return false;
    }

    private static bool TryGetAssignment(StatementSyntax statement, out string accumulatorName, out string valueName)
    {
        accumulatorName = string.Empty;
        valueName = string.Empty;
        statement = UnwrapSingleStatement(statement);

        if (statement is not ExpressionStatementSyntax expression
            || expression.Expression is not AssignmentExpressionSyntax write)
        {
            return false;
        }

        if (!write.IsKind(SyntaxKind.SimpleAssignmentExpression))
        {
            return false;
        }

        if (write.Left is not IdentifierNameSyntax accumulator || write.Right is not IdentifierNameSyntax value)
        {
            return false;
        }

        accumulatorName = accumulator.Identifier.ValueText;
        valueName = value.Identifier.ValueText;
        return true;
    }

    private static bool IsZeroNumber(ExpressionSyntax initializer)
    {
        return NumericValue.TryGetLiteralDouble(initializer, out var value) && value is 0d;
    }
}
