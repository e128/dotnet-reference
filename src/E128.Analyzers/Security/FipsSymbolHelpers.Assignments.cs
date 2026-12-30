using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Security;

internal static partial class FipsSymbolHelpers
{
    private static ILocalSymbol? GetReceivingLocal(IOperation creation)
    {
        var child = creation;
        var current = creation.Parent;
        while (current is IConversionOperation)
        {
            child = current;
            current = current.Parent;
        }

        switch (current)
        {
            case IVariableInitializerOperation { Parent: IVariableDeclaratorOperation declarator }:
                return declarator.Symbol;
            case ISimpleAssignmentOperation { Target: ILocalReferenceOperation target } assignment when assignment.Value == child:
                return target.Local;
            default:
                return null;
        }
    }

    private static bool TryGetDeconstructedPairs(
        IDeconstructionAssignmentOperation assignment,
        out ImmutableArray<IOperation> targets,
        out ImmutableArray<IOperation> values)
    {
        if (assignment.Target is ITupleOperation target &&
            OperationUnwrapper.Conversions(assignment.Value) is ITupleOperation value &&
            target.Elements.Length == value.Elements.Length)
        {
            targets = target.Elements;
            values = value.Elements;

            return true;
        }

        targets = default;
        values = default;

        return false;
    }

    /// <summary>
    ///     Returns true when a constructor or static constructor of the field's type writes the field. A
    ///     <c lang="csharp">readonly</c> field then holds its initializer only until the constructor runs.
    /// </summary>
    private static bool IsAssignedInConstructor(IFieldSymbol field, Compilation compilation)
    {
        var cache = AssignedInConstructorCache.GetValue(
            compilation,
            static _ => new ConcurrentDictionary<IFieldSymbol, bool>(SymbolEqualityComparer.Default));

        if (cache.TryGetValue(field, out var assigned))
        {
            return assigned;
        }

        assigned = ComputeIsAssignedInConstructor(field, compilation);
        _ = cache.TryAdd(field, assigned);

        return assigned;
    }

    private static bool ComputeIsAssignedInConstructor(IFieldSymbol field, Compilation compilation)
    {
        foreach (var constructor in field.ContainingType.Constructors)
        {
            if (HasFieldWrite(constructor, field, compilation))
            {
                return true;
            }
        }

        foreach (var member in field.ContainingType.GetMembers())
        {
            if (member is IPropertySymbol { SetMethod.IsInitOnly: true, SetMethod: { } setter } &&
                HasFieldWrite(setter, field, compilation))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasFieldWrite(IMethodSymbol method, IFieldSymbol field, Compilation compilation)
    {
        foreach (var reference in method.DeclaringSyntaxReferences)
        {
            var syntax = reference.GetSyntax(CancellationToken.None);
            if (!compilation.ContainsSyntaxTree(syntax.SyntaxTree) ||
                compilation.GetSemanticModel(syntax.SyntaxTree).GetOperation(syntax, CancellationToken.None) is not { } body)
            {
                continue;
            }

            foreach (var descendant in body.Descendants())
            {
                if (descendant is IFieldReferenceOperation other &&
                    SymbolEqualityComparer.Default.Equals(other.Field, field) &&
                    IsWrite(other))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    ///     Returns true when no statement in the enclosing body assigns the local, passes it by <c lang="csharp">ref</c> or
    ///     <c lang="csharp">out</c>, increments it, exposes its address, or binds a writable <c lang="csharp">ref</c> alias to it.
    /// </summary>
    private static bool IsNeverReassigned(ILocalReferenceOperation reference)
    {
        var root = (IOperation)reference;
        while (root.Parent is not null)
        {
            root = root.Parent;
        }

        var written = WrittenLocalsCache.GetValue(root, ComputeWrittenLocals);

        return !written.Contains(reference.Local);
    }

    private static HashSet<ILocalSymbol> ComputeWrittenLocals(IOperation root)
    {
        var written = new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default);

        foreach (var descendant in root.Descendants())
        {
            if (descendant is ILocalReferenceOperation other && IsWrite(other))
            {
                written.Add(other.Local);
            }
        }

        return written;
    }

    /// <summary>
    ///     Returns true when <paramref name="reference" /> writes its target: an assignment or compound
    ///     assignment target, the value of a <c lang="csharp">ref</c> assignment, a <c lang="csharp">ref</c>
    ///     or <c lang="csharp">out</c> argument, an increment, an address-of operand, a deconstruction
    ///     target, a branch of a <c lang="csharp">ref</c> conditional, or the target of a writable
    ///     <c lang="csharp">ref</c> alias.
    /// </summary>
    internal static bool IsWrite(IOperation reference)
    {
        return reference.Parent switch
        {
            IAssignmentOperation assignment => IsAssignmentWrite(assignment, reference),
            IVariableInitializerOperation initializer => IsWritableRefAlias(initializer),
            IConditionalOperation conditional => IsRefConditionalBranch(conditional, reference),
            _ => IsOtherWrite(reference),
        };
    }

    private static bool IsOtherWrite(IOperation reference)
    {
        return reference.Parent switch
        {
            IAddressOfOperation or IIncrementOrDecrementOperation => true,
            IArgumentOperation argument => argument.Parameter?.RefKind is RefKind.Ref or RefKind.Out,
            ITupleOperation tuple => IsDeconstructionTarget(tuple),
            _ => false,
        };
    }

    private static bool IsDeconstructionTarget(ITupleOperation tuple)
    {
        var outermost = tuple;
        while (outermost.Parent is ITupleOperation enclosing)
        {
            outermost = enclosing;
        }

        return outermost.Parent is IDeconstructionAssignmentOperation deconstruction
            && deconstruction.Target == outermost;
    }

    private static bool IsAssignmentWrite(IAssignmentOperation assignment, IOperation reference)
    {
        return assignment.Target == reference ||
            (assignment is ISimpleAssignmentOperation { IsRef: true } refAssignment && refAssignment.Value == reference);
    }

    private static bool IsWritableRefAlias(IVariableInitializerOperation initializer)
    {
        return initializer.Parent is IVariableDeclaratorOperation { Symbol.RefKind: RefKind.Ref };
    }

    private static bool IsRefConditionalBranch(IConditionalOperation conditional, IOperation reference)
    {
        return conditional.IsRef && (conditional.WhenTrue == reference || conditional.WhenFalse == reference);
    }
}
