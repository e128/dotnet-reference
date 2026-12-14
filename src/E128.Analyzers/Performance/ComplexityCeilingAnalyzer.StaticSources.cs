using System;
using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Performance;

public sealed partial class ComplexityCeilingAnalyzer
{
    /// <summary>
    ///     A static readonly array field whose initializer fixes its length cannot grow, so a loop
    ///     over it has a constant trip count. A mutable static collection or a field computed by a
    ///     call does not qualify, because its size can change at run time.
    /// </summary>
    private static bool IsFixedStaticSource(IOperation source, CancellationToken cancellationToken)
    {
        return UnwrapImplicitConversion(source) is IFieldReferenceOperation field
               && IsFixedStaticArray(field.Field, cancellationToken);
    }

    private static bool BoundsByFixedStaticLength(IOperation? condition, CancellationToken cancellationToken)
    {
        return condition is IBinaryOperation binary
               && (IsFixedStaticLength(binary.LeftOperand, cancellationToken)
                   || IsFixedStaticLength(binary.RightOperand, cancellationToken));
    }

    private static bool IsFixedStaticLength(IOperation operand, CancellationToken cancellationToken)
    {
        if (UnwrapImplicitConversion(operand) is not IPropertyReferenceOperation length
            || !string.Equals(length.Property.Name, "Length", StringComparison.Ordinal)
            || length.Instance is not { } instance)
        {
            return false;
        }

        return UnwrapImplicitConversion(instance) is IFieldReferenceOperation field
               && IsFixedStaticArray(field.Field, cancellationToken);
    }

    private static bool IsFixedStaticArray(IFieldSymbol field, CancellationToken cancellationToken)
    {
        if (!field.IsStatic || !field.IsReadOnly || field.Type is not IArrayTypeSymbol)
        {
            return false;
        }

        foreach (var reference in field.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax(cancellationToken) is VariableDeclaratorSyntax { Initializer.Value: { } value }
                && IsFixedInitializer(value))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsFixedInitializer(ExpressionSyntax value)
    {
        return value is ArrayCreationExpressionSyntax { Initializer: not null }
               || value is ImplicitArrayCreationExpressionSyntax
               || value is CollectionExpressionSyntax { Elements.Count: > 0 }
               || value.IsKind(SyntaxKind.ArrayInitializerExpression);
    }

    /// <summary>
    ///     An enclosing loop that claims each element once through a failed set add, such as
    ///     <c lang="csharp">if (!seen.Add(node)) break;</c>, adds no depth. Each element is processed
    ///     once, so the inner work sums to the data size instead of its square.
    /// </summary>
    private static bool IsClaimOnceStep(ILoopOperation loop, ILoopOperation enclosing)
    {
        var source = GetTripCountSource(loop);
        var body = GetBodyOperation(enclosing);

        if (source is null || body is null)
        {
            return false;
        }

        foreach (var operation in DescendantsOutsideNestedLoops(body))
        {
            if (operation is IConditionalOperation conditional
                && IsFailedSetAdd(conditional.Condition, out var claimed)
                && ExitsLoop(conditional.WhenTrue)
                && ReferencesSymbol(source, claimed))
            {
                return true;
            }
        }

        return false;
    }

    private static IOperation? GetBodyOperation(ILoopOperation loop)
    {
        return loop switch
        {
            IForEachLoopOperation forEachLoop => forEachLoop.Body,
            IForLoopOperation forLoop => forLoop.Body,
            IWhileLoopOperation whileLoop => whileLoop.Body,
            _ => null,
        };
    }

    private static IEnumerable<IOperation> DescendantsOutsideNestedLoops(IOperation root)
    {
        var pending = new Stack<IOperation>();
        pending.Push(root);

        while (pending.Count > 0)
        {
            var current = pending.Pop();
            yield return current;

            foreach (var child in current.ChildOperations)
            {
                if (child is ILoopOperation
                    || child.Kind is OperationKind.AnonymousFunction or OperationKind.LocalFunction)
                {
                    continue;
                }

                pending.Push(child);
            }
        }
    }

    private static bool IsFailedSetAdd(IOperation condition, out ISymbol? claimed)
    {
        claimed = null;

        if (condition is not IUnaryOperation { OperatorKind: UnaryOperatorKind.Not } negation
            || negation.Operand is not IInvocationOperation add
            || add.Instance is not { } instance
            || add.Arguments.Length is not 1
            || !string.Equals(add.TargetMethod.Name, "Add", StringComparison.Ordinal)
            || add.TargetMethod.ReturnType.SpecialType is not SpecialType.System_Boolean
            || instance.Type is not { } instanceType
            || !IsSetType(instanceType))
        {
            return false;
        }

        return TryGetSymbol(add.Arguments[0].Value, out claimed);
    }

    private static bool IsSetType(ITypeSymbol type)
    {
        if (string.Equals(type.OriginalDefinition.MetadataName, "HashSet`1", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var interfaceType in type.AllInterfaces)
        {
            if (string.Equals(interfaceType.OriginalDefinition.MetadataName, "ISet`1", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ExitsLoop(IOperation? branch)
    {
        if (branch is null)
        {
            return false;
        }

        foreach (var operation in branch.DescendantsAndSelf())
        {
            if (operation is IBranchOperation { BranchKind: BranchKind.Break or BranchKind.Continue }
                or IReturnOperation)
            {
                return true;
            }
        }

        return false;
    }

    private static bool ReferencesSymbol(IOperation source, ISymbol? symbol)
    {
        if (symbol is null)
        {
            return false;
        }

        foreach (var operation in source.DescendantsAndSelf())
        {
            if (TryGetSymbol(operation, out var referenced)
                && SymbolEqualityComparer.Default.Equals(referenced, symbol))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryGetSymbol(IOperation operation, out ISymbol? symbol)
    {
        symbol = UnwrapImplicitConversion(operation) switch
        {
            ILocalReferenceOperation local => local.Local,
            IParameterReferenceOperation parameter => parameter.Parameter,
            IFieldReferenceOperation field => field.Field,
            _ => null,
        };

        return symbol is not null;
    }

    private static IOperation UnwrapImplicitConversion(IOperation operation)
    {
        while (operation is IConversionOperation { IsImplicit: true } conversion)
        {
            operation = conversion.Operand;
        }

        return operation;
    }
}
