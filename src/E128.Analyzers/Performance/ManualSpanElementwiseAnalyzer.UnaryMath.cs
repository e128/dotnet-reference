using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

public sealed partial class ManualSpanElementwiseAnalyzer
{
    private const int RoundMaxArguments = 3;

    private const int RoundDigitsArgumentIndex = 1;

    private const int RoundModeArgumentIndex = 2;

    private static readonly ImmutableHashSet<string> UnaryMathNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Abs", "Sin", "Cos", "Tan", "Asin", "Acos", "Atan",
        "Sinh", "Cosh", "Tanh", "Exp", "Log", "Log2", "Log10",
        "Sqrt", "Ceiling", "Floor", "Truncate");

    private static bool IsUnaryMathName(string name)
    {
        return UnaryMathNames.Contains(name);
    }

    private static ElementwiseMatch? TryMatchUnaryMath(
        InvocationExpressionSyntax invocation,
        IMethodSymbol method,
        MatchScope scope)
    {
        var arguments = invocation.ArgumentList.Arguments;
        if (arguments.Count is not SingleArgumentCount
            || !TryGetUnarySource(arguments[0].Expression, scope, out var source))
        {
            return null;
        }

        var element = FloatingUnaryElement(source, scope);
        if (element is null
            || !SymbolEqualityComparer.Default.Equals(method.ReturnType, element)
            || !scope.Context.SupportsUnary(method.Name, element))
        {
            return null;
        }

        return new ElementwiseMatch(ElementwiseShape.Unary, method.Name, scope.Destination, [source], []);
    }

    private static ElementwiseMatch? TryMatchRound(InvocationExpressionSyntax invocation, MatchScope scope)
    {
        var arguments = invocation.ArgumentList.Arguments;
        if (arguments.Count is < 1 or > RoundMaxArguments
            || !TryGetUnarySource(arguments[0].Expression, scope, out var source))
        {
            return null;
        }

        var element = FloatingUnaryElement(source, scope);
        if (element is null)
        {
            return null;
        }

        return arguments.Count is 1
            ? TryMatchRoundSingle(element, source, scope)
            : TryMatchRoundWithDigits(arguments, element, source, scope);
    }

    private static ElementwiseMatch? TryMatchRoundSingle(
        ITypeSymbol element,
        ExpressionSyntax source,
        MatchScope scope)
    {
        return scope.Context.SupportsUnary(RoundOperation, element)
            ? new ElementwiseMatch(ElementwiseShape.Unary, RoundOperation, scope.Destination, [source], [])
            : null;
    }

    private static ElementwiseMatch? TryMatchRoundWithDigits(
        SeparatedSyntaxList<ArgumentSyntax> arguments,
        ITypeSymbol element,
        ExpressionSyntax source,
        MatchScope scope)
    {
        var digits = arguments[RoundDigitsArgumentIndex].Expression;
        if (scope.Model.GetTypeInfo(digits, scope.CancellationToken).ConvertedType?.SpecialType is not SpecialType.System_Int32
            || !IsScalarExpression(digits, scope)
            || (arguments.Count is RoundMaxArguments && !IsScalarExpression(arguments[RoundModeArgumentIndex].Expression, scope))
            || !scope.Context.SupportsRound(element))
        {
            return null;
        }

        var mode = arguments.Count is RoundMaxArguments
            ? arguments[RoundModeArgumentIndex].Expression
            : SyntaxFactory.ParseExpression("MidpointRounding.ToEven");
        return new ElementwiseMatch(
            ElementwiseShape.Round,
            RoundOperation,
            scope.Destination,
            [source],
            [arguments[RoundDigitsArgumentIndex].Expression, mode]);
    }
}
