using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Security;

internal static class ReceiverAssignments
{
    internal static IEnumerable<ISimpleAssignmentOperation> Find(IAssignmentOperation assignment)
    {
        var candidates = new List<ISimpleAssignmentOperation>();
        Collect(assignment, candidates);
        return LastAssignmentPerTarget(candidates);
    }

    private static void Collect(IAssignmentOperation assignment, List<ISimpleAssignmentOperation> candidates)
    {
        if (!TryGetAnchor(assignment, candidates, out var anchor, out var receiver)
            || !receiver.IsKnown
            || EnclosingBlock(anchor) is not { } block)
        {
            return;
        }

        AddBlockAssignments(block, assignment, receiver, candidates);
    }

    private static bool TryGetAnchor(
        IAssignmentOperation assignment,
        List<ISimpleAssignmentOperation> candidates,
        out IOperation anchor,
        out Receiver receiver)
    {
        if (assignment.Parent is IObjectOrCollectionInitializerOperation initializer)
        {
            foreach (var entry in initializer.Initializers)
            {
                if (entry is ISimpleAssignmentOperation sibling)
                {
                    candidates.Add(sibling);
                }
            }

            if (initializer.Parent is not IObjectCreationOperation creation)
            {
                anchor = assignment;
                receiver = default;
                return false;
            }

            anchor = creation;
            receiver = ReceiverOf(creation);
            return true;
        }

        anchor = assignment;
        receiver = assignment.Target is IPropertyReferenceOperation { Instance: { } instance }
            ? new Receiver(instance, null)
            : default;
        return true;
    }

    private static void AddBlockAssignments(
        IBlockOperation block,
        IAssignmentOperation assignment,
        Receiver receiver,
        List<ISimpleAssignmentOperation> candidates)
    {
        foreach (var statement in block.Operations)
        {
            if (statement is IExpressionStatementOperation { Operation: ISimpleAssignmentOperation other }
                && !ReferenceEquals(other, assignment)
                && other.Target is IPropertyReferenceOperation { Instance: { } otherInstance }
                && receiver.Matches(otherInstance))
            {
                candidates.Add(other);
            }
            else if (statement is IVariableDeclarationGroupOperation group)
            {
                AddGroupAssignments(group, assignment, receiver, candidates);
            }
        }
    }

    private static void AddGroupAssignments(
        IVariableDeclarationGroupOperation group,
        IAssignmentOperation assignment,
        Receiver receiver,
        List<ISimpleAssignmentOperation> candidates)
    {
        foreach (var entry in DeclaredInitializerAssignments(group, receiver))
        {
            if (!ReferenceEquals(entry, assignment))
            {
                candidates.Add(entry);
            }
        }
    }

    private static IEnumerable<ISimpleAssignmentOperation> LastAssignmentPerTarget(List<ISimpleAssignmentOperation> candidates)
    {
        var lastIndex = new Dictionary<ISymbol, int>(SymbolEqualityComparer.Default);
        for (var i = 0; i < candidates.Count; i++)
        {
            if (TargetSymbol(candidates[i]) is { } symbol)
            {
                lastIndex[symbol] = i;
            }
        }

        for (var i = 0; i < candidates.Count; i++)
        {
            var symbol = TargetSymbol(candidates[i]);
            if (symbol is null || lastIndex[symbol] == i)
            {
                yield return candidates[i];
            }
        }
    }

    private static ISymbol? TargetSymbol(ISimpleAssignmentOperation assignment)
    {
        return assignment.Target switch
        {
            IPropertyReferenceOperation { Arguments.IsEmpty: true } property => property.Property,
            IFieldReferenceOperation field => field.Field,
            _ => null,
        };
    }

    internal static bool SameReceiver(IOperation? left, IOperation? right)
    {
        left = Strip(left);
        right = Strip(right);

        switch (left)
        {
            case ILocalReferenceOperation leftLocal:
                return right is ILocalReferenceOperation rightLocal
                    && SymbolEqualityComparer.Default.Equals(leftLocal.Local, rightLocal.Local);

            case IParameterReferenceOperation leftParameter:
                return right is IParameterReferenceOperation rightParameter
                    && SymbolEqualityComparer.Default.Equals(leftParameter.Parameter, rightParameter.Parameter);

            case IFieldReferenceOperation leftField:
                return right is IFieldReferenceOperation rightField
                    && SymbolEqualityComparer.Default.Equals(leftField.Field, rightField.Field)
                    && (leftField.Field.IsStatic || SameReceiver(leftField.Instance, rightField.Instance));

            case IPropertyReferenceOperation { Arguments.IsEmpty: true } leftProperty:
                return right is IPropertyReferenceOperation { Arguments.IsEmpty: true } rightProperty
                    && SymbolEqualityComparer.Default.Equals(leftProperty.Property, rightProperty.Property)
                    && (leftProperty.Property.IsStatic || SameReceiver(leftProperty.Instance, rightProperty.Instance));

            case IInstanceReferenceOperation:
                return right is IInstanceReferenceOperation;

            default:
                return false;
        }
    }

    internal static IOperation? Strip(IOperation? operation)
    {
        var current = operation;
        while (true)
        {
            switch (current)
            {
                case IConversionOperation { OperatorMethod: null } conversion:
                    current = conversion.Operand;
                    break;
                case IParenthesizedOperation parenthesized:
                    current = parenthesized.Operand;
                    break;
                default:
                    return current;
            }
        }
    }

    private static Receiver ReceiverOf(IObjectCreationOperation creation)
    {
        for (var parent = creation.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is IConversionOperation or IParenthesizedOperation)
            {
                continue;
            }

            return parent switch
            {
                IVariableInitializerOperation { Parent: IVariableDeclaratorOperation declarator } => new Receiver(null, declarator.Symbol),
                ISimpleAssignmentOperation stored when ReferenceEquals(Strip(stored.Value), creation) => new Receiver(stored.Target, null),
                _ => default,
            };
        }

        return default;
    }

    private static IEnumerable<ISimpleAssignmentOperation> DeclaredInitializerAssignments(IVariableDeclarationGroupOperation group, Receiver receiver)
    {
        foreach (var declaration in group.Declarations)
        {
            foreach (var declarator in declaration.Declarators)
            {
                foreach (var entry in InitializerAssignments(declarator, receiver))
                {
                    yield return entry;
                }
            }
        }
    }

    private static IEnumerable<ISimpleAssignmentOperation> InitializerAssignments(IVariableDeclaratorOperation declarator, Receiver receiver)
    {
        if (declarator.Initializer is not { } variableInitializer
            || Strip(variableInitializer.Value) is not IObjectCreationOperation { Initializer: { } creationInitializer }
            || !receiver.IsDeclaredBy(declarator))
        {
            yield break;
        }

        foreach (var entry in creationInitializer.Initializers)
        {
            if (entry is ISimpleAssignmentOperation sibling)
            {
                yield return sibling;
            }
        }
    }

    private static IBlockOperation? EnclosingBlock(IOperation operation)
    {
        for (var parent = operation.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is IBlockOperation block)
            {
                return block;
            }
        }

        return null;
    }

    private readonly struct Receiver : IEquatable<Receiver>
    {
        internal Receiver(IOperation? operation, ILocalSymbol? declaredLocal)
        {
            Operation = operation;
            DeclaredLocal = declaredLocal;
        }

        private IOperation? Operation { get; }

        private ILocalSymbol? DeclaredLocal { get; }

        internal bool IsKnown => Operation is not null || DeclaredLocal is not null;

        internal bool Matches(IOperation candidate)
        {
            return DeclaredLocal is not null
                ? Strip(candidate) is ILocalReferenceOperation local && SymbolEqualityComparer.Default.Equals(local.Local, DeclaredLocal)
                : SameReceiver(candidate, Operation);
        }

        internal bool IsDeclaredBy(IVariableDeclaratorOperation declarator)
        {
            return DeclaredLocal is not null
                ? SymbolEqualityComparer.Default.Equals(declarator.Symbol, DeclaredLocal)
                : Strip(Operation) is ILocalReferenceOperation local && SymbolEqualityComparer.Default.Equals(declarator.Symbol, local.Local);
        }

        public override bool Equals([NotNullWhen(true)] object? obj)
        {
            return obj is Receiver other && Equals(other);
        }

        public bool Equals(Receiver other)
        {
            return ReferenceEquals(Operation, other.Operation)
                && SymbolEqualityComparer.Default.Equals(DeclaredLocal, other.DeclaredLocal);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (RuntimeHelpers.GetHashCode(Operation) * 397) ^ (DeclaredLocal is null ? 0 : StringComparer.Ordinal.GetHashCode(DeclaredLocal.Name));
            }
        }

        public override string ToString()
        {
            return DeclaredLocal?.Name ?? Operation?.Syntax.ToString() ?? string.Empty;
        }
    }
}
