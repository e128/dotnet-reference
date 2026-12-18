using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

public sealed partial class ManualSpanElementwiseAnalyzer
{
    private static ElementwiseMatch? TryMatchConvertTruncating(CastExpressionSyntax cast, MatchScope scope)
    {
        if (!CastTargetsDestination(cast, scope)
            || !IsIntegralElement(scope.DestinationElement)
            || !TryGetUnarySource(cast.Expression, scope, out var source))
        {
            return null;
        }

        if (GetElementType(source, scope) is not { } element
            || !IsFloatingElement(element)
            || !scope.Context.SupportsConvertTruncating(element, scope.DestinationElement))
        {
            return null;
        }

        return new ElementwiseMatch(ElementwiseShape.Unary, ConvertTruncatingOperation, scope.Destination, [source], []);
    }

    private static ElementwiseMatch? TryMatchIsNaN(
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

        if (GetElementType(source, scope) is not { } element
            || !IsFloatingElement(element)
            || !SymbolEqualityComparer.Default.Equals(element, method.ContainingType)
            || !IsBoolean(scope.DestinationElement, scope))
        {
            return null;
        }

        if (!scope.Context.SupportsIsNaN(element))
        {
            return null;
        }

        return new ElementwiseMatch(ElementwiseShape.Unary, IsNaNOperation, scope.Destination, [source], []);
    }

    private static ElementwiseMatch? TryMatchIsPow2(InvocationExpressionSyntax invocation, MatchScope scope)
    {
        var arguments = invocation.ArgumentList.Arguments;
        if (arguments.Count is not SingleArgumentCount
            || !TryGetUnarySource(arguments[0].Expression, scope, out var source))
        {
            return null;
        }

        if (GetElementType(source, scope) is not { } element
            || !IsIntegerElement(element)
            || !IsBoolean(scope.DestinationElement, scope))
        {
            return null;
        }

        if (!scope.Context.SupportsIsPow2(element))
        {
            return null;
        }

        return new ElementwiseMatch(ElementwiseShape.Unary, IsPow2Operation, scope.Destination, [source], []);
    }

    private static string? BinaryOperationName(BinaryExpressionSyntax binary)
    {
        if (binary.IsKind(SyntaxKind.AddExpression))
        {
            return AddOperation;
        }

        if (binary.IsKind(SyntaxKind.MultiplyExpression))
        {
            return MultiplyOperation;
        }

        if (binary.IsKind(SyntaxKind.DivideExpression))
        {
            return DivideOperation;
        }

        return binary.IsKind(SyntaxKind.ModuloExpression) ? RemainderOperation : null;
    }

    private static bool IsMathType(INamedTypeSymbol? type)
    {
        return TypeSymbols.IsNamed(type, "Math", "System")
            || TypeSymbols.IsNamed(type, "MathF", "System");
    }

    private static bool IsBitOperationsType(INamedTypeSymbol? type)
    {
        return TypeSymbols.IsNamed(type, "BitOperations", "System.Numerics");
    }

    private static bool IsBitOperationsMethod(
        InvocationExpressionSyntax invocation,
        string name,
        MatchScope scope)
    {
        return scope.Model.GetSymbolInfo(invocation, scope.CancellationToken).Symbol is IMethodSymbol method
            && method.IsStatic
            && string.Equals(method.Name, name, StringComparison.Ordinal)
            && IsBitOperationsType(method.ContainingType);
    }

    private static bool CastTargetsDestination(CastExpressionSyntax cast, MatchScope scope)
    {
        return SymbolEqualityComparer.Default.Equals(
            scope.Model.GetTypeInfo(cast.Type, scope.CancellationToken).Type,
            scope.DestinationElement);
    }

    private static bool IsBoolean(ITypeSymbol element, MatchScope scope)
    {
        return SymbolEqualityComparer.Default.Equals(element, scope.Context.Boolean);
    }

    private static bool IsFloatingElement(ITypeSymbol element)
    {
        return element.SpecialType is SpecialType.System_Single or SpecialType.System_Double;
    }

    private static bool IsIntegerElement(ITypeSymbol element)
    {
        return element.SpecialType is SpecialType.System_Int32
            or SpecialType.System_UInt32
            or SpecialType.System_Int64
            or SpecialType.System_UInt64;
    }

    private static bool IsIntegralElement(ITypeSymbol element)
    {
        return element.SpecialType is SpecialType.System_SByte
            or SpecialType.System_Byte
            or SpecialType.System_Int16
            or SpecialType.System_UInt16
            or SpecialType.System_Int32
            or SpecialType.System_UInt32
            or SpecialType.System_Int64
            or SpecialType.System_UInt64;
    }

    private static ITypeSymbol? FloatingUnaryElement(ExpressionSyntax source, MatchScope scope)
    {
        return GetElementType(source, scope) is { } element
               && IsFloatingElement(element)
               && SymbolEqualityComparer.Default.Equals(element, scope.DestinationElement)
            ? element
            : null;
    }

    private static bool TryGetUnarySource(
        ExpressionSyntax argument,
        MatchScope scope,
        [NotNullWhen(true)] out ExpressionSyntax? source)
    {
        source = null;
        if (!TryGetOperand(argument, scope.Index, scope.Model, scope.CancellationToken, out var receiver)
            || !IsLengthDriver(scope.Bound, receiver))
        {
            return false;
        }

        source = receiver;
        return true;
    }

    private static bool IsScalarExpression(ExpressionSyntax expression, MatchScope scope)
    {
        foreach (var node in expression.DescendantNodesAndSelf())
        {
            if (!IsScalarNode(node, scope))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsScalarNode(SyntaxNode node, MatchScope scope)
    {
        return node switch
        {
            ElementAccessExpressionSyntax => false,
            InvocationExpressionSyntax => false,
            AssignmentExpressionSyntax => false,
            ExpressionSyntax when IsMutatingUnary(node) => false,
            IdentifierNameSyntax identifier => IsScalarIdentifier(identifier, scope),
            MemberAccessExpressionSyntax access => IsScalarFieldAccess(access, scope),
            _ => true
        };
    }

    private static bool IsMutatingUnary(SyntaxNode node)
    {
        return node switch
        {
            PrefixUnaryExpressionSyntax prefix when prefix.IsKind(SyntaxKind.PreIncrementExpression)
                || prefix.IsKind(SyntaxKind.PreDecrementExpression) => true,
            PostfixUnaryExpressionSyntax postfix when postfix.IsKind(SyntaxKind.PostIncrementExpression)
                || postfix.IsKind(SyntaxKind.PostDecrementExpression) => true,
            _ => false
        };
    }

    private static bool IsScalarIdentifier(IdentifierNameSyntax identifier, MatchScope scope)
    {
        if (string.Equals(identifier.Identifier.ValueText, scope.Index, StringComparison.Ordinal))
        {
            return false;
        }

        return scope.Model.GetSymbolInfo(identifier, scope.CancellationToken).Symbol
               is ILocalSymbol or IParameterSymbol or IFieldSymbol or INamedTypeSymbol or INamespaceSymbol;
    }

    private static bool IsScalarFieldAccess(MemberAccessExpressionSyntax access, MatchScope scope)
    {
        return scope.Model.GetSymbolInfo(access, scope.CancellationToken).Symbol is IFieldSymbol or INamedTypeSymbol;
    }

    private static bool IsOneLiteral(ExpressionSyntax expression)
    {
        return NumericValue.TryGetLiteralDouble(expression, out var value) && value is 1d;
    }

    private static bool IsLengthDriver(ExpressionSyntax bound, ExpressionSyntax operand)
    {
        return SyntaxFactory.AreEquivalent(bound, operand);
    }

    private static ITypeSymbol? GetElementType(ExpressionSyntax receiver, MatchScope scope)
    {
        return SpanElementType.GetElementType(
            scope.Model,
            receiver,
            scope.Context.Span,
            scope.Context.ReadOnlySpan,
            scope.CancellationToken);
    }

    private static AssignmentExpressionSyntax? GetSingleAssignment(StatementSyntax body)
    {
        var statement = body is BlockSyntax { Statements.Count: 1 } block ? block.Statements[0] : body;

        return statement is ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax assignment }
               && assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
            ? assignment
            : null;
    }

    private static bool TryGetOperand(
        ExpressionSyntax? expression,
        string index,
        SemanticModel model,
        CancellationToken cancellationToken,
        [NotNullWhen(true)] out ExpressionSyntax? receiver)
    {
        receiver = null;

        if (expression is not ElementAccessExpressionSyntax { ArgumentList.Arguments.Count: 1 } elementAccess
            || elementAccess.ArgumentList.Arguments[0].Expression is not IdentifierNameSyntax indexName
            || !string.Equals(indexName.Identifier.ValueText, index, StringComparison.Ordinal))
        {
            return false;
        }

        var candidate = elementAccess.Expression;

        if (candidate.DescendantNodesAndSelf().Any(static node => node is InvocationExpressionSyntax)
            || model.GetSymbolInfo(candidate, cancellationToken).Symbol is not (ILocalSymbol or IParameterSymbol or IFieldSymbol))
        {
            return false;
        }

        receiver = candidate;
        return true;
    }

    private sealed class MatchScope
    {
        public MatchScope(
            string index,
            ExpressionSyntax bound,
            ExpressionSyntax destination,
            ITypeSymbol destinationElement,
            SemanticModel model,
            ElementwiseContext context,
            CancellationToken cancellationToken)
        {
            Index = index;
            Bound = bound;
            Destination = destination;
            DestinationElement = destinationElement;
            Model = model;
            Context = context;
            CancellationToken = cancellationToken;
        }

        public string Index { get; }

        public ExpressionSyntax Bound { get; }

        public ExpressionSyntax Destination { get; }

        public ITypeSymbol DestinationElement { get; }

        public SemanticModel Model { get; }

        public ElementwiseContext Context { get; }

        public CancellationToken CancellationToken { get; }
    }
}
