using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128361: Reports a membership test written as an IndexOf comparison for a string or a
///     char or byte span. Contains asks the same question without computing a position.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SpanMembershipIndexOfAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128361";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Membership test through IndexOf",
        "Use Contains instead of comparing the IndexOf result with a membership bound",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "IndexOf computes a position that the comparison discards. Contains asks the same " +
        "membership question without the position.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeComparison, SyntaxKind.GreaterThanOrEqualExpression);
        context.RegisterSyntaxNodeAction(AnalyzeComparison, SyntaxKind.GreaterThanExpression);
        context.RegisterSyntaxNodeAction(AnalyzeComparison, SyntaxKind.NotEqualsExpression);
        context.RegisterSyntaxNodeAction(AnalyzeComparison, SyntaxKind.EqualsExpression);
        context.RegisterSyntaxNodeAction(AnalyzeComparison, SyntaxKind.LessThanExpression);
        context.RegisterSyntaxNodeAction(AnalyzeComparison, SyntaxKind.LessThanOrEqualExpression);
    }

    private static void AnalyzeComparison(SyntaxNodeAnalysisContext context)
    {
        var comparison = (BinaryExpressionSyntax)context.Node;
        if (MembershipCall(comparison, context) is not
            {
                Invocation: var invocation,
                Bound: var bound,
            }
            || context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol
                is not IMethodSymbol { Name: "IndexOf", IsStatic: false } method
            || IsInsideExpressionTree(comparison, context)
            || !IsReportable(comparison, bound, method, invocation, context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, comparison.GetLocation()));
    }

    private static (InvocationExpressionSyntax Invocation, int Bound)? MembershipCall(
        BinaryExpressionSyntax comparison,
        SyntaxNodeAnalysisContext context)
    {
        if (IsMembershipBound(comparison.Left, context) is { } leftBound
            && comparison.Right is InvocationExpressionSyntax left)
        {
            return IsMembershipForm(Flip(comparison.Kind()), leftBound) ? (left, leftBound) : null;
        }

        return IsMembershipBound(comparison.Right, context) is { } rightBound
               && comparison.Left is InvocationExpressionSyntax right
               && IsMembershipForm(comparison.Kind(), rightBound)
            ? (right, rightBound)
            : null;
    }

    private static bool IsReportable(
        BinaryExpressionSyntax comparison,
        int bound,
        IMethodSymbol method,
        InvocationExpressionSyntax invocation,
        SyntaxNodeAnalysisContext context)
    {
        var receiver = method.ReceiverType;
        if (receiver is null)
        {
            return false;
        }

        if (receiver.SpecialType is SpecialType.System_String)
        {
            return !IsCa2249Owned(comparison.Kind(), bound)
                && IsOrdinal(method, invocation, context)
                && HasContainsString(method, context.Compilation);
        }

        return HasContainsSpan(receiver);
    }

    private static SyntaxKind Flip(SyntaxKind kind)
    {
        if (kind is SyntaxKind.LessThanExpression or SyntaxKind.LessThanOrEqualExpression)
        {
            return kind is SyntaxKind.LessThanExpression
                ? SyntaxKind.GreaterThanExpression
                : SyntaxKind.GreaterThanOrEqualExpression;
        }

        if (kind is SyntaxKind.GreaterThanExpression or SyntaxKind.GreaterThanOrEqualExpression)
        {
            return kind is SyntaxKind.GreaterThanExpression
                ? SyntaxKind.LessThanExpression
                : SyntaxKind.LessThanOrEqualExpression;
        }

        return kind;
    }

    private static bool IsMembershipForm(SyntaxKind kind, int bound)
    {
        if (kind is SyntaxKind.GreaterThanOrEqualExpression or SyntaxKind.LessThanExpression)
        {
            return bound is 0;
        }

        return kind is SyntaxKind.GreaterThanExpression
                or SyntaxKind.LessThanOrEqualExpression
                or SyntaxKind.EqualsExpression
                or SyntaxKind.NotEqualsExpression
               && bound is -1;
    }

    private static bool IsCa2249Owned(SyntaxKind kind, int bound)
    {
        return (kind is SyntaxKind.GreaterThanOrEqualExpression && bound is 0)
            || (kind is SyntaxKind.NotEqualsExpression && bound is -1)
            || (kind is SyntaxKind.EqualsExpression && bound is -1);
    }

    private static bool IsOrdinal(
        IMethodSymbol method,
        InvocationExpressionSyntax invocation,
        SyntaxNodeAnalysisContext context)
    {
        for (var i = 0; i < method.Parameters.Length; i++)
        {
            if (IsStringComparisonType(method.Parameters[i].Type))
            {
                return IsOrdinalArgument(invocation, i, context);
            }
        }

        for (var i = 0; i < method.Parameters.Length; i++)
        {
            if (method.Parameters[i].Type.SpecialType is SpecialType.System_String)
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsOrdinalArgument(
        InvocationExpressionSyntax invocation,
        int index,
        SyntaxNodeAnalysisContext context)
    {
        if (index >= invocation.ArgumentList.Arguments.Count)
        {
            return false;
        }

        var argument = invocation.ArgumentList.Arguments[index];
        var name = context.SemanticModel.GetSymbolInfo(argument.Expression, context.CancellationToken)
            .Symbol is IFieldSymbol field
            ? field.Name
            : null;
        return string.Equals(name, "Ordinal", StringComparison.Ordinal)
            || string.Equals(name, "OrdinalIgnoreCase", StringComparison.Ordinal);
    }

    private static bool IsStringComparisonType(ITypeSymbol type)
    {
        return string.Equals(type.Name, "StringComparison", StringComparison.Ordinal);
    }

    private static bool HasContainsSpan(ITypeSymbol receiver)
    {
        return TrySpanElement(receiver, out _);
    }

    private static bool HasContainsString(IMethodSymbol method, Compilation compilation)
    {
        var searchType = SpecialType.None;
        var needsComparison = false;
        foreach (var parameter in method.Parameters)
        {
            if (parameter.Type.SpecialType is SpecialType.System_String or SpecialType.System_Char)
            {
                searchType = parameter.Type.SpecialType;
            }

            needsComparison |= IsStringComparisonType(parameter.Type);
        }

        if (searchType is not (SpecialType.System_String or SpecialType.System_Char))
        {
            return false;
        }

        var stringType = compilation.GetSpecialType(SpecialType.System_String);
        foreach (var member in stringType.GetMembers("Contains"))
        {
            if (member is IMethodSymbol { Parameters.Length: > 0 } candidate
                && candidate.Parameters[0].Type.SpecialType == searchType
                && HasComparisonParameter(candidate) == needsComparison)
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasComparisonParameter(IMethodSymbol method)
    {
        foreach (var parameter in method.Parameters)
        {
            if (IsStringComparisonType(parameter.Type))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TrySpanElement(ITypeSymbol receiver, out ITypeSymbol element)
    {
        element = receiver;
        if (receiver is not INamedTypeSymbol named || named.TypeArguments.Length is not 1)
        {
            return false;
        }

        if (!string.Equals(named.Name, "Span", StringComparison.Ordinal)
            && !string.Equals(named.Name, "ReadOnlySpan", StringComparison.Ordinal))
        {
            return false;
        }

        element = named.TypeArguments[0];
        return element.SpecialType is SpecialType.System_Char or SpecialType.System_Byte;
    }

    private static bool IsInsideExpressionTree(SyntaxNode node, SyntaxNodeAnalysisContext context)
    {
        for (var current = node.Parent; current is not null; current = current.Parent)
        {
            if (current is not AnonymousFunctionExpressionSyntax lambda)
            {
                continue;
            }

            var type = context.SemanticModel.GetTypeInfo(lambda, context.CancellationToken).ConvertedType;
            return type is INamedTypeSymbol named
                && string.Equals(named.Name, "Expression", StringComparison.Ordinal);
        }

        return false;
    }

    private static int? IsMembershipBound(
        ExpressionSyntax expression,
        SyntaxNodeAnalysisContext context)
    {
        if (!IsNumericLiteral(expression))
        {
            return null;
        }

        return context.SemanticModel.GetConstantValue(expression, context.CancellationToken)
            is { HasValue: true, Value: int value } && value is 0 or -1
            ? value
            : null;
    }

    private static bool IsNumericLiteral(ExpressionSyntax expression)
    {
        return expression is LiteralExpressionSyntax or PrefixUnaryExpressionSyntax
        {
            RawKind: (int)SyntaxKind.UnaryMinusExpression,
            Operand: LiteralExpressionSyntax,
        };
    }
}
