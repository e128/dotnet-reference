using System;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128361: Reports a membership test written as an IndexOf comparison for a string or a
///     char or byte span. Contains asks the same question without computing a position.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SpanMembershipIndexOfAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128361";

    private const int ValueAndComparisonParameterCount = 2;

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
        if (TryMatch(comparison, context.SemanticModel, context.CancellationToken) is null)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, comparison.GetLocation()));
    }

    internal static MembershipMatch? TryMatch(
        BinaryExpressionSyntax comparison,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (MembershipCall(comparison, semanticModel, cancellationToken) is not
            {
                Invocation: var invocation,
                Bound: var bound,
                Negated: var negated,
            }
            || semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol
                is not IMethodSymbol { Name: "IndexOf", IsStatic: false } method
            || !IsFrameworkContainer(method, semanticModel.Compilation)
            || !IsMembershipOverload(method)
            || IsInsideExpressionTree(comparison, semanticModel, cancellationToken)
            || !IsReportable(comparison, bound, method, invocation, semanticModel, cancellationToken))
        {
            return null;
        }

        return new MembershipMatch(invocation, negated);
    }

    private static (InvocationExpressionSyntax Invocation, int Bound, bool Negated)? MembershipCall(
        BinaryExpressionSyntax comparison,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (IsMembershipBound(comparison.Left, semanticModel, cancellationToken) is { } leftBound
            && comparison.Right is InvocationExpressionSyntax left)
        {
            var flipped = Flip(comparison.Kind());
            return IsMembershipForm(flipped, leftBound) ? (left, leftBound, IsNegatedForm(flipped)) : null;
        }

        return IsMembershipBound(comparison.Right, semanticModel, cancellationToken) is { } rightBound
               && comparison.Left is InvocationExpressionSyntax right
               && IsMembershipForm(comparison.Kind(), rightBound)
            ? (right, rightBound, IsNegatedForm(comparison.Kind()))
            : null;
    }

    private static bool IsReportable(
        BinaryExpressionSyntax comparison,
        int bound,
        IMethodSymbol method,
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var receiver = method.ReceiverType;
        if (receiver is null)
        {
            return false;
        }

        if (receiver.SpecialType is SpecialType.System_String)
        {
            return !IsCa2249Owned(comparison.Kind(), bound)
                && IsOrdinal(method, invocation, semanticModel, cancellationToken)
                && HasContainsString(method, semanticModel.Compilation);
        }

        return IsFrameworkSpan(receiver, semanticModel.Compilation);
    }

    private static bool IsFrameworkContainer(IMethodSymbol method, Compilation compilation)
    {
        var container = method.ContainingType;
        if (container is null)
        {
            return false;
        }

        return container.SpecialType is SpecialType.System_String
            || IsFrameworkSpan(container, compilation)
            || (method.ReducedFrom is not null
                && TypeSymbols.IsNamed(container, "MemoryExtensions", "System")
                && !SymbolEqualityComparer.Default.Equals(container.ContainingAssembly, compilation.Assembly));
    }

    private static bool IsMembershipOverload(IMethodSymbol method)
    {
        return method.Parameters.Length is 1
            || (method.Parameters.Length is ValueAndComparisonParameterCount && IsStringComparisonType(method.Parameters[1].Type));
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

    private static bool IsNegatedForm(SyntaxKind kind)
    {
        return kind is SyntaxKind.LessThanExpression
            or SyntaxKind.EqualsExpression
            or SyntaxKind.LessThanOrEqualExpression;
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
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        for (var i = 0; i < method.Parameters.Length; i++)
        {
            if (IsStringComparisonType(method.Parameters[i].Type))
            {
                return IsOrdinalArgument(invocation, i, semanticModel, cancellationToken);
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
        int ordinal,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (semanticModel.GetOperation(invocation, cancellationToken) is not IInvocationOperation operation)
        {
            return false;
        }

        foreach (var argument in operation.Arguments)
        {
            if (argument.Parameter?.Ordinal != ordinal)
            {
                continue;
            }

            if (StripConversions(argument.Value) is not IFieldReferenceOperation field)
            {
                return false;
            }

            return string.Equals(field.Field.Name, "Ordinal", StringComparison.Ordinal)
                || string.Equals(field.Field.Name, "OrdinalIgnoreCase", StringComparison.Ordinal);
        }

        return false;
    }

    private static IOperation StripConversions(IOperation operation)
    {
        var current = operation;
        while (current is IConversionOperation conversion)
        {
            current = conversion.Operand;
        }

        return current;
    }

    private static bool IsStringComparisonType(ITypeSymbol type)
    {
        return TypeSymbols.IsNamed(type, "StringComparison", "System");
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

    private static bool IsFrameworkSpan(ITypeSymbol receiver, Compilation compilation)
    {
        if (receiver is not INamedTypeSymbol named
            || named.TypeArguments.Length is not 1
            || SymbolEqualityComparer.Default.Equals(named.ContainingAssembly, compilation.Assembly))
        {
            return false;
        }

        if (!TypeSymbols.IsNamed(named, "Span", "System")
            && !TypeSymbols.IsNamed(named, "ReadOnlySpan", "System"))
        {
            return false;
        }

        return named.TypeArguments[0].SpecialType is SpecialType.System_Char or SpecialType.System_Byte;
    }

    private static bool IsInsideExpressionTree(
        SyntaxNode node,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        for (var current = node.Parent; current is not null; current = current.Parent)
        {
            if (current is not AnonymousFunctionExpressionSyntax lambda)
            {
                continue;
            }

            var type = semanticModel.GetTypeInfo(lambda, cancellationToken).ConvertedType;
            return type is INamedTypeSymbol named
                && string.Equals(named.Name, "Expression", StringComparison.Ordinal);
        }

        return false;
    }

    private static int? IsMembershipBound(
        ExpressionSyntax expression,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (!IsNumericLiteral(expression))
        {
            return null;
        }

        return semanticModel.GetConstantValue(expression, cancellationToken)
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

    internal sealed class MembershipMatch
    {
        internal MembershipMatch(InvocationExpressionSyntax invocation, bool negated)
        {
            Invocation = invocation;
            Negated = negated;
        }

        internal InvocationExpressionSyntax Invocation { get; }

        internal bool Negated { get; }
    }
}
