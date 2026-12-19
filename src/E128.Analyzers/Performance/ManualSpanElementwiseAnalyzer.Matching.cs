using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

public sealed partial class ManualSpanElementwiseAnalyzer
{
    private const int ClampArgumentCount = 3;
    private const int SingleArgumentCount = 1;
    private const int ClampValueArgument = 0;
    private const int ClampMinimumArgument = 1;
    private const int ClampMaximumArgument = 2;

    internal static ElementwiseMatch? TryMatch(
        ForStatementSyntax forStatement,
        SemanticModel model,
        ElementwiseContext context,
        CancellationToken cancellationToken)
    {
        if (!IndexedForLoop.TryMatch(forStatement, out var index, out var bound, out var body) || bound is null)
        {
            return null;
        }

        if (GetSingleAssignment(body) is not { } assignment
            || !TryGetOperand(assignment.Left, index, model, cancellationToken, out var destination))
        {
            return null;
        }

        if (SpanElementType.GetElementType(model, destination, context.Span, context.ReadOnlySpan, cancellationToken)
            is not { } destinationElement)
        {
            return null;
        }

        var scope = new MatchScope(index, bound, destination, destinationElement, model, context, cancellationToken);

        return TryMatchRight(assignment.Right, scope);
    }

    private static ElementwiseMatch? TryMatchRight(ExpressionSyntax right, MatchScope scope)
    {
        return right switch
        {
            BinaryExpressionSyntax binary => TryMatchBinary(binary, scope),
            CastExpressionSyntax cast => TryMatchCast(cast, scope),
            InvocationExpressionSyntax invocation => TryMatchInvocation(invocation, scope),
            _ => null
        };
    }

    private static ElementwiseMatch? TryMatchBinary(BinaryExpressionSyntax binary, MatchScope scope)
    {
        if (BinaryOperationName(binary) is { } operation
            && TryMatchBinarySpans(operation, binary, scope) is { } match)
        {
            return match;
        }

        return TryMatchIncrementOrDecrement(binary, scope);
    }

    private static ElementwiseMatch? TryMatchBinarySpans(
        string operation,
        BinaryExpressionSyntax binary,
        MatchScope scope)
    {
        if (!TryGetOperand(binary.Left, scope.Index, scope.Model, scope.CancellationToken, out var left)
            || !TryGetOperand(binary.Right, scope.Index, scope.Model, scope.CancellationToken, out var right))
        {
            return null;
        }

        if (!IsLengthDriver(scope.Bound, left) && !IsLengthDriver(scope.Bound, right))
        {
            return null;
        }

        var element = BinarySpanElement(left, right, scope);
        if (element is null || !scope.Context.SupportsBinary(operation, element))
        {
            return null;
        }

        ImmutableArray<ExpressionSyntax> sources = IsLengthDriver(scope.Bound, left)
            ? [left, right]
            : [right, left];

        return new ElementwiseMatch(ElementwiseShape.Binary, operation, scope.Destination, sources, []);
    }

    private static ITypeSymbol? BinarySpanElement(
        ExpressionSyntax left,
        ExpressionSyntax right,
        MatchScope scope)
    {
        return GetElementType(left, scope) is { } element
               && IsFloatingElement(element)
               && SymbolEqualityComparer.Default.Equals(GetElementType(right, scope), element)
               && SymbolEqualityComparer.Default.Equals(element, scope.DestinationElement)
            ? element
            : null;
    }

    private static ElementwiseMatch? TryMatchIncrementOrDecrement(BinaryExpressionSyntax binary, MatchScope scope)
    {
        var operation = IncrementOperationName(binary);
        if (operation is null
            || !IsOneLiteral(binary.Right)
            || !TryGetUnarySource(binary.Left, scope, out var source))
        {
            return null;
        }

        var element = FloatingUnaryElement(source, scope);
        if (element is null || !scope.Context.SupportsUnary(operation, element))
        {
            return null;
        }

        return new ElementwiseMatch(ElementwiseShape.Unary, operation, scope.Destination, [source], []);
    }

    private static string? IncrementOperationName(BinaryExpressionSyntax binary)
    {
        if (binary.IsKind(SyntaxKind.AddExpression))
        {
            return IncrementOperation;
        }

        return binary.IsKind(SyntaxKind.SubtractExpression) ? DecrementOperation : null;
    }

    private static ElementwiseMatch? TryMatchCast(CastExpressionSyntax cast, MatchScope scope)
    {
        if (cast.Expression is not InvocationExpressionSyntax invocation)
        {
            return TryMatchConvertTruncating(cast, scope);
        }

        return IsBitOperationsMethod(invocation, LeadingZeroCountOperation, scope)
            ? TryMatchLeadingZeroCount(invocation, cast, scope)
            : null;
    }

    private static ElementwiseMatch? TryMatchInvocation(InvocationExpressionSyntax invocation, MatchScope scope)
    {
        if (scope.Model.GetSymbolInfo(invocation, scope.CancellationToken).Symbol is not IMethodSymbol { IsStatic: true } method)
        {
            return null;
        }

        if (IsUnaryMathName(method.Name) && IsMathType(method.ContainingType))
        {
            return TryMatchUnaryMath(invocation, method, scope);
        }

        return method.Name switch
        {
            ClampOperation when IsMathType(method.ContainingType) => TryMatchClamp(invocation, scope),
            RoundOperation when IsMathType(method.ContainingType) => TryMatchRound(invocation, scope),
            IsNaNOperation when IsFloatingElement(method.ContainingType) => TryMatchIsNaN(invocation, method, scope),
            LeadingZeroCountOperation when IsBitOperationsType(method.ContainingType) =>
                TryMatchLeadingZeroCount(invocation, null, scope),
            IsPow2Operation when IsBitOperationsType(method.ContainingType) => TryMatchIsPow2(invocation, scope),
            _ => null
        };
    }

    private static ElementwiseMatch? TryMatchClamp(InvocationExpressionSyntax invocation, MatchScope scope)
    {
        var arguments = invocation.ArgumentList.Arguments;
        if (arguments.Count is not ClampArgumentCount
            || !TryGetUnarySource(arguments[ClampValueArgument].Expression, scope, out var source)
            || !IsScalarExpression(arguments[ClampMinimumArgument].Expression, scope)
            || !IsScalarExpression(arguments[ClampMaximumArgument].Expression, scope))
        {
            return null;
        }

        var element = FloatingUnaryElement(source, scope);
        if (element is null || !scope.Context.SupportsClamp(element))
        {
            return null;
        }

        return new ElementwiseMatch(
            ElementwiseShape.Clamp,
            ClampOperation,
            scope.Destination,
            [source],
            [arguments[ClampMinimumArgument].Expression, arguments[ClampMaximumArgument].Expression]);
    }

    private static ElementwiseMatch? TryMatchLeadingZeroCount(
        InvocationExpressionSyntax invocation,
        CastExpressionSyntax? outerCast,
        MatchScope scope)
    {
        var arguments = invocation.ArgumentList.Arguments;
        if (arguments.Count is not SingleArgumentCount
            || (outerCast is not null && !CastTargetsDestination(outerCast, scope)))
        {
            return null;
        }

        if (!TryGetLeadingZeroInput(arguments[0].Expression, scope, out var source, out var element)
            || !scope.Context.SupportsLeadingZeroCount(element))
        {
            return null;
        }

        return new ElementwiseMatch(ElementwiseShape.Unary, LeadingZeroCountOperation, scope.Destination, [source], []);
    }

    private static bool TryGetLeadingZeroInput(
        ExpressionSyntax argument,
        MatchScope scope,
        [NotNullWhen(true)] out ExpressionSyntax? source,
        [NotNullWhen(true)] out ITypeSymbol? element)
    {
        source = null;
        element = null;

        var operand = argument;
        ITypeSymbol? castTarget = null;
        if (argument is CastExpressionSyntax cast)
        {
            operand = cast.Expression;
            castTarget = scope.Model.GetTypeInfo(cast.Type, scope.CancellationToken).Type;
            if (castTarget is null)
            {
                return false;
            }
        }

        if (!TryGetUnarySource(operand, scope, out var receiver))
        {
            return false;
        }

        if (GetElementType(receiver, scope) is not { } receiverElement
            || !SymbolEqualityComparer.Default.Equals(receiverElement, scope.DestinationElement)
            || !IsLeadingZeroInput(receiverElement, castTarget))
        {
            return false;
        }

        source = receiver;
        element = receiverElement;
        return true;
    }

    private static bool IsLeadingZeroInput(ITypeSymbol element, ITypeSymbol? castTarget)
    {
        if (element.SpecialType is SpecialType.System_UInt32 or SpecialType.System_UInt64)
        {
            return castTarget is null;
        }

        if (element.SpecialType is SpecialType.System_Int32)
        {
            return castTarget?.SpecialType is SpecialType.System_UInt32;
        }

        return element.SpecialType is SpecialType.System_Int64
            && castTarget?.SpecialType is SpecialType.System_UInt64;
    }
}
