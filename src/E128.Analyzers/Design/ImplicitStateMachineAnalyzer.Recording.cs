using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Design;

public sealed partial class ImplicitStateMachineAnalyzer
{
    private static void RecordWrite(
        OperationAnalysisContext context,
        ConcurrentDictionary<ISymbol, TypeEvidence> evidenceMap,
        INamedTypeSymbol? obsoleteAttribute,
        INamedTypeSymbol? unsafeType,
        ConcurrentDictionary<ILocalSymbol, RefAlias> aliases,
        ConcurrentQueue<DeferredWrite> deferredWrites)
    {
        if (context.Operation is not IAssignmentOperation assignment
            || context.ContainingSymbol is not { } body
            || context.ContainingSymbol.ContainingType is not { } containingType)
        {
            return;
        }

        if (assignment is ISimpleAssignmentOperation { IsRef: true } refAssignment)
        {
            RecordRefReassignment(refAssignment, evidenceMap, obsoleteAttribute, aliases, context);
            return;
        }

        if (OperationUnwrapper.Conversions(assignment.Target) is ILocalReferenceOperation { Local.IsRef: true } localReference)
        {
            RecordLocalWrite(assignment, localReference.Local, body, containingType, aliases, deferredWrites);
            return;
        }

        RecordTargetWrite(
            assignment,
            body,
            containingType,
            evidenceMap,
            obsoleteAttribute,
            unsafeType,
            context.CancellationToken);
    }

    private static void RecordTargetWrite(
        IAssignmentOperation assignment,
        ISymbol body,
        INamedTypeSymbol containingType,
        ConcurrentDictionary<ISymbol, TypeEvidence> evidenceMap,
        INamedTypeSymbol? obsoleteAttribute,
        INamedTypeSymbol? unsafeType,
        System.Threading.CancellationToken cancellationToken)
    {
        if (assignment.Target is IInvocationOperation refInvocation
            && TryRecordRefReturnWrite(assignment, refInvocation, body, containingType, evidenceMap, obsoleteAttribute, cancellationToken))
        {
            return;
        }

        if (TryGetWriteMember(assignment.Target, unsafeType) is not { } memberReference)
        {
            return;
        }

        var value = GetWriteValue(assignment);

        if (TryRecordNullableWrite(assignment, memberReference, body, containingType, evidenceMap, obsoleteAttribute, cancellationToken))
        {
            return;
        }

        if (TryResolveWriteTarget(memberReference, containingType, evidenceMap, obsoleteAttribute, cancellationToken) is not { } target)
        {
            return;
        }

        target.Evidence.AddWrite((
            target.Member,
            value,
            GetBodyKey(assignment, body),
            assignment.Syntax.GetLocation(),
            target.IsInternal));
    }

    private static bool? GetWriteValue(IAssignmentOperation assignment)
    {
        return assignment is ISimpleAssignmentOperation simpleAssignment
            ? GetConstantBool(simpleAssignment.Value)
            : null;
    }

    private static bool TryRecordRefReturnWrite(
        IAssignmentOperation assignment,
        IInvocationOperation invocation,
        ISymbol body,
        INamedTypeSymbol containingType,
        ConcurrentDictionary<ISymbol, TypeEvidence> evidenceMap,
        INamedTypeSymbol? obsoleteAttribute,
        System.Threading.CancellationToken cancellationToken)
    {
        var method = invocation.TargetMethod;
        if (!method.ReturnsByRef
            || !IsThisInstance(invocation.Instance)
            || method.ContainingType is not { } owner
            || ResolveRefReturnField(method, owner, cancellationToken) is not { } field
            || GetEvidence(evidenceMap, owner, obsoleteAttribute, cancellationToken) is not { } evidence)
        {
            return false;
        }

        var member = evidence.Resolve(field);
        if (!evidence.IsCandidate(member))
        {
            return false;
        }

        evidence.AddWrite((
            member,
            GetWriteValue(assignment),
            GetBodyKey(assignment, body),
            assignment.Syntax.GetLocation(),
            SymbolEqualityComparer.Default.Equals(owner, containingType)));
        return true;
    }

    private static bool IsThisInstance(IOperation? instance)
    {
        return instance is null or IInstanceReferenceOperation
        {
            ReferenceKind: InstanceReferenceKind.ContainingTypeInstance
        };
    }

    private static bool ContainsField(List<IFieldSymbol> fields, IFieldSymbol field)
    {
        foreach (var existing in fields)
        {
            if (SymbolEqualityComparer.Default.Equals(existing, field))
            {
                return true;
            }
        }

        return false;
    }

    private static IFieldSymbol? ResolveRefReturnField(
        IMethodSymbol method,
        INamedTypeSymbol owner,
        System.Threading.CancellationToken cancellationToken)
    {
        var fields = new List<IFieldSymbol>();

        foreach (var reference in method.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax(cancellationToken) is not MethodDeclarationSyntax declaration)
            {
                return null;
            }

            foreach (var expression in RefReturnExpressions(declaration))
            {
                if (GetSimpleMemberName(expression) is not { } name
                    || FindFieldInHierarchy(owner, name) is not { } field)
                {
                    return null;
                }

                if (!ContainsField(fields, field))
                {
                    fields.Add(field);
                }
            }
        }

        return fields.Count is 1 ? fields[0] : null;
    }

    private static IEnumerable<ExpressionSyntax> RefReturnExpressions(MethodDeclarationSyntax method)
    {
        if (method.ExpressionBody?.Expression is RefExpressionSyntax expressionBody)
        {
            yield return expressionBody.Expression;
        }

        if (method.Body is not { } body)
        {
            yield break;
        }

        foreach (var statement in body.DescendantNodes().OfType<ReturnStatementSyntax>())
        {
            if (statement.Expression is RefExpressionSyntax returned)
            {
                yield return returned.Expression;
            }
        }
    }

    private static IFieldSymbol? FindFieldInHierarchy(INamedTypeSymbol type, string name)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (FindField(current, name) is { } field)
            {
                return field;
            }
        }

        return null;
    }

    private static IMemberReferenceOperation? TryGetWriteMember(IOperation target, INamedTypeSymbol? unsafeType)
    {
        if (target is IMemberReferenceOperation memberReference)
        {
            return memberReference;
        }

        if (target is not IInvocationOperation invocation
            || !IsUnsafeRefInvocation(invocation, unsafeType)
            || invocation.Arguments.Length is 0
            || OperationUnwrapper.Conversions(invocation.Arguments[0].Value) is not IFieldReferenceOperation fieldReference)
        {
            return null;
        }

        return fieldReference;
    }

    private static bool IsUnsafeRefInvocation(IInvocationOperation invocation, INamedTypeSymbol? unsafeType)
    {
        return unsafeType is not null
               && SymbolEqualityComparer.Default.Equals(invocation.TargetMethod.ContainingType, unsafeType)
               && (string.Equals(invocation.TargetMethod.Name, "AsRef", StringComparison.Ordinal)
                   || string.Equals(invocation.TargetMethod.Name, "As", StringComparison.Ordinal));
    }

    private static void RecordLocalWrite(
        IAssignmentOperation assignment,
        ILocalSymbol local,
        ISymbol body,
        INamedTypeSymbol containingType,
        ConcurrentDictionary<ILocalSymbol, RefAlias> aliases,
        ConcurrentQueue<DeferredWrite> deferredWrites)
    {
        var isSimple = assignment is ISimpleAssignmentOperation;
        var value = isSimple ? GetConstantBool(assignment.Value) : null;
        var isNull = isSimple && IsNullConstant(assignment.Value);
        var bodyKey = GetBodyKey(assignment, body);
        var location = assignment.Syntax.GetLocation();

        if (aliases.TryGetValue(local, out var alias))
        {
            AddAliasWrite(alias, value, isNull, bodyKey, location, containingType);
            return;
        }

        deferredWrites.Enqueue(new DeferredWrite(local, value, isNull, bodyKey, location, containingType));
    }

    private static void AddAliasWrite(
        RefAlias alias,
        bool? value,
        bool isNull,
        ISymbol body,
        Location location,
        INamedTypeSymbol containingType)
    {
        if (alias.Ambiguous)
        {
            return;
        }

        var isInternal = SymbolEqualityComparer.Default.Equals(alias.Evidence.Type, containingType.OriginalDefinition);
        if (alias.Evidence.IsCandidate(alias.Member))
        {
            alias.Evidence.AddWrite((alias.Member, value, body, location, isInternal));
        }
        else if (alias.Evidence.ContainsNullableCandidate(alias.Member))
        {
            alias.Evidence.AddNullableWrite(new NullableWrite(alias.Member, isNull, body, location));
        }
    }

    private static void RecordRefAlias(
        OperationAnalysisContext context,
        ConcurrentDictionary<ISymbol, TypeEvidence> evidenceMap,
        INamedTypeSymbol? obsoleteAttribute,
        ConcurrentDictionary<ILocalSymbol, RefAlias> aliases)
    {
        if (context.Operation is not IVariableDeclaratorOperation declarator
            || declarator.Symbol is not ILocalSymbol { IsRef: true } local
            || declarator.GetVariableInitializer()?.Value is not { } initializer
            || context.ContainingSymbol?.ContainingType is null)
        {
            return;
        }

        RecordAliasTarget(local, initializer, evidenceMap, obsoleteAttribute, aliases, context.CancellationToken);
    }

    private static void RecordRefReassignment(
        ISimpleAssignmentOperation assignment,
        ConcurrentDictionary<ISymbol, TypeEvidence> evidenceMap,
        INamedTypeSymbol? obsoleteAttribute,
        ConcurrentDictionary<ILocalSymbol, RefAlias> aliases,
        OperationAnalysisContext context)
    {
        if (OperationUnwrapper.Conversions(assignment.Target) is not ILocalReferenceOperation { Local: { } local }
            || context.ContainingSymbol?.ContainingType is null)
        {
            return;
        }

        RecordAliasTarget(local, assignment.Value, evidenceMap, obsoleteAttribute, aliases, context.CancellationToken);
    }

    private static void RecordAliasTarget(
        ILocalSymbol local,
        IOperation value,
        ConcurrentDictionary<ISymbol, TypeEvidence> evidenceMap,
        INamedTypeSymbol? obsoleteAttribute,
        ConcurrentDictionary<ILocalSymbol, RefAlias> aliases,
        System.Threading.CancellationToken cancellationToken)
    {
        if (OperationUnwrapper.Conversions(value) is not IFieldReferenceOperation
            {
                Instance: IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance }
            } fieldReference
            || fieldReference.Field.ContainingType is not { } owner
            || GetEvidence(evidenceMap, owner, obsoleteAttribute, cancellationToken) is not { } evidence)
        {
            return;
        }

        var member = ResolveAliasMember(evidence, fieldReference.Field);
        if (member is null)
        {
            return;
        }

        _ = aliases.AddOrUpdate(
            local,
            _ => new RefAlias(evidence, member),
            (_, existing) => RefAlias.Merge(existing, evidence, member));
    }

    private static ISymbol? ResolveAliasMember(TypeEvidence evidence, IFieldSymbol field)
    {
        var member = evidence.Resolve(field);
        if (evidence.IsCandidate(member))
        {
            return member;
        }

        return evidence.ContainsNullableCandidate(field) ? evidence.ResolveNullable(field) : null;
    }

    private static (TypeEvidence Evidence, ISymbol Member, bool IsInternal)? TryResolveWriteTarget(
        IMemberReferenceOperation memberReference,
        INamedTypeSymbol containingType,
        ConcurrentDictionary<ISymbol, TypeEvidence> evidenceMap,
        INamedTypeSymbol? obsoleteAttribute,
        System.Threading.CancellationToken cancellationToken)
    {
        if (memberReference.Member.ContainingType is not { } owner
            || !IsWriteInstanceValid(memberReference, owner, containingType)
            || GetEvidence(evidenceMap, owner, obsoleteAttribute, cancellationToken) is not { } evidence)
        {
            return null;
        }

        var member = evidence.Resolve(memberReference.Member);
        if (!evidence.IsCandidate(member))
        {
            return null;
        }

        var isInternal = SymbolEqualityComparer.Default.Equals(owner, containingType);
        return (evidence, member, isInternal);
    }

    private static bool TryRecordNullableWrite(
        IAssignmentOperation assignment,
        IMemberReferenceOperation memberReference,
        ISymbol body,
        INamedTypeSymbol containingType,
        ConcurrentDictionary<ISymbol, TypeEvidence> evidenceMap,
        INamedTypeSymbol? obsoleteAttribute,
        System.Threading.CancellationToken cancellationToken)
    {
        if (assignment is not ISimpleAssignmentOperation
            || memberReference.Instance is not IInstanceReferenceOperation
            {
                ReferenceKind: InstanceReferenceKind.ContainingTypeInstance
            }
            || memberReference.Member.ContainingType is not { } owner
            || !SymbolEqualityComparer.Default.Equals(owner, containingType)
            || GetEvidence(evidenceMap, owner, obsoleteAttribute, cancellationToken) is not { } evidence
            || !evidence.ContainsNullableCandidate(memberReference.Member))
        {
            return false;
        }

        evidence.AddNullableWrite(new NullableWrite(
            evidence.ResolveNullable(memberReference.Member),
            IsNullConstant(assignment.Value),
            GetBodyKey(assignment, body),
            assignment.Syntax.GetLocation()));
        return true;
    }

    private static bool IsWriteInstanceValid(
        IMemberReferenceOperation memberReference,
        INamedTypeSymbol owner,
        INamedTypeSymbol containingType)
    {
        if (SymbolEqualityComparer.Default.Equals(owner, containingType))
        {
            return memberReference.Instance is IInstanceReferenceOperation
            {
                ReferenceKind: InstanceReferenceKind.ContainingTypeInstance
            };
        }

        return memberReference.Instance is not null && !owner.DeclaringSyntaxReferences.IsEmpty;
    }

    private static void RecordConditionRead(
        OperationAnalysisContext context,
        ConcurrentDictionary<ISymbol, TypeEvidence> evidenceMap,
        INamedTypeSymbol? obsoleteAttribute)
    {
        var condition = GetCondition(context.Operation);

        if (condition is null || context.ContainingSymbol?.ContainingType is not { } containingType)
        {
            return;
        }

        var evidence = GetEvidence(evidenceMap, containingType, obsoleteAttribute, context.CancellationToken);
        if (evidence is null)
        {
            return;
        }

        RecordReadEvidence(condition, evidence);
        if (context.Operation is not IConditionalOperation conditional)
        {
            return;
        }

        RecordUnionRead(conditional, evidence);
    }

    private static void RecordReadEvidence(IOperation condition, TypeEvidence evidence)
    {
        var collected = CollectConditionMembers(condition, evidence);
        if (collected.Members.Count is 0 && collected.LocalMembers.Count is 0)
        {
            return;
        }

        evidence.AddRead(new ReadRecord(
            [.. collected.Members],
            [.. collected.Negated],
            [.. collected.Nullable],
            [.. collected.LocalMembers],
            [.. collected.LocalNegated],
            condition.Syntax.GetLocation()));
    }

    private static CollectedMembers CollectConditionMembers(IOperation condition, TypeEvidence evidence)
    {
        var collected = new CollectedMembers();
        foreach (var descendant in condition.DescendantsAndSelf())
        {
            AddMemberReference(descendant, condition, evidence, collected);
            AddLocalReference(descendant, condition, collected);
        }

        return collected;
    }

    private static void AddMemberReference(
        IOperation operation,
        IOperation condition,
        TypeEvidence evidence,
        CollectedMembers collected)
    {
        if (operation is not IMemberReferenceOperation
            {
                Instance: IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance }
            } memberReference)
        {
            return;
        }

        var member = evidence.Resolve(memberReference.Member);
        if (evidence.IsCandidate(member))
        {
            _ = collected.Members.Add(member);
            if (IsNegated(memberReference, condition))
            {
                _ = collected.Negated.Add(member);
            }

            return;
        }

        if (!evidence.ContainsNullableCandidate(memberReference.Member))
        {
            return;
        }

        _ = collected.Nullable.Add(evidence.ResolveNullable(memberReference.Member));
    }

    private static void AddLocalReference(IOperation operation, IOperation condition, CollectedMembers collected)
    {
        if (operation is not ILocalReferenceOperation { Local.IsRef: true } localReference)
        {
            return;
        }

        _ = collected.LocalMembers.Add(localReference.Local);
        if (!IsNegated(localReference, condition))
        {
            return;
        }

        _ = collected.LocalNegated.Add(localReference.Local);
    }

    private static void RecordUnionRead(IConditionalOperation conditional, TypeEvidence evidence)
    {
        if (!TryGetNullTest(conditional.Condition, evidence, out var nullable, out var nullWhenTrue)
            || nullable is null)
        {
            return;
        }

        var branch = nullWhenTrue ? conditional.WhenFalse : conditional.WhenTrue;
        foreach (var descendant in branch.DescendantsAndSelf())
        {
            if (descendant is IConditionalOperation nested
                && TryGetBoolReadThrough(nested.Condition, nullable, out var boolMember)
                && boolMember is not null)
            {
                evidence.AddUnionRead(new UnionRead(nullable, boolMember, nested.Condition.Syntax.GetLocation()));
                return;
            }
        }
    }

    private static bool TryGetNullTest(
        IOperation condition,
        TypeEvidence evidence,
        out ISymbol? nullable,
        out bool nullWhenTrue)
    {
        nullable = null;
        nullWhenTrue = false;

        switch (OperationUnwrapper.Conversions(condition))
        {
            case IBinaryOperation { OperatorKind: BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals } binary:
                return TryGetComparisonNullTest(binary, evidence, out nullable, out nullWhenTrue);

            case IIsPatternOperation { Pattern: IConstantPatternOperation constant } pattern
                when IsNullConstant(constant.Value):
                if (!TryGetNullableMember(pattern.Value, evidence, out nullable))
                {
                    return false;
                }

                nullWhenTrue = true;
                return true;

            case IIsPatternOperation { Pattern: INegatedPatternOperation { Pattern: IConstantPatternOperation inner } } pattern
                when IsNullConstant(inner.Value):
                if (!TryGetNullableMember(pattern.Value, evidence, out nullable))
                {
                    return false;
                }

                nullWhenTrue = false;
                return true;

            default:
                return false;
        }
    }

    private static bool TryGetComparisonNullTest(
        IBinaryOperation binary,
        TypeEvidence evidence,
        out ISymbol? nullable,
        out bool nullWhenTrue)
    {
        nullWhenTrue = binary.OperatorKind is BinaryOperatorKind.Equals;
        if (IsNullConstant(binary.RightOperand))
        {
            return TryGetNullableMember(binary.LeftOperand, evidence, out nullable);
        }

        nullable = null;
        return IsNullConstant(binary.LeftOperand) && TryGetNullableMember(binary.RightOperand, evidence, out nullable);
    }

    private static bool TryGetNullableMember(IOperation operation, TypeEvidence evidence, out ISymbol? nullable)
    {
        nullable = null;
        if (OperationUnwrapper.Conversions(operation) is not IMemberReferenceOperation
            {
                Instance: IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance }
            } memberReference
            || !evidence.ContainsNullableCandidate(memberReference.Member))
        {
            return false;
        }

        nullable = evidence.ResolveNullable(memberReference.Member);
        return true;
    }

    private static bool TryGetBoolReadThrough(IOperation condition, ISymbol nullable, out ISymbol? boolMember)
    {
        boolMember = null;
        foreach (var descendant in condition.DescendantsAndSelf())
        {
            if (descendant is IMemberReferenceOperation reference
                && IsBooleanMember(reference.Member)
                && ReceiverIs(reference, nullable))
            {
                boolMember = reference.Member;
                return true;
            }
        }

        return false;
    }

    private static bool IsBooleanMember(ISymbol member)
    {
        return !member.IsStatic
               && member switch
               {
                   IFieldSymbol field => field.Type.SpecialType is SpecialType.System_Boolean,
                   IPropertySymbol property => property.Type.SpecialType is SpecialType.System_Boolean,
                   _ => false
               };
    }

    private static bool ReceiverIs(IMemberReferenceOperation reference, ISymbol nullable)
    {
        return reference.Instance switch
        {
            IMemberReferenceOperation instance => SymbolEqualityComparer.Default.Equals(instance.Member, nullable),
            IConditionalAccessInstanceOperation accessInstance
                when accessInstance.Parent is IConditionalAccessOperation access
                     && OperationUnwrapper.Conversions(access.Operation) is IMemberReferenceOperation target =>
                SymbolEqualityComparer.Default.Equals(target.Member, nullable),
            _ => false
        };
    }

    private static void RecordInvocation(
        OperationAnalysisContext context,
        ConcurrentDictionary<ISymbol, TypeEvidence> evidenceMap,
        INamedTypeSymbol? obsoleteAttribute,
        INamedTypeSymbol? interlockedType,
        INamedTypeSymbol? volatileType)
    {
        if (context.Operation is not IInvocationOperation invocation
            || GetWrittenField(invocation, interlockedType, volatileType) is not { } fieldReference
            || context.ContainingSymbol?.ContainingType is not { } containingType
            || GetEvidence(evidenceMap, containingType, obsoleteAttribute, context.CancellationToken) is not { } evidence
            || context.ContainingSymbol is not { } body)
        {
            return;
        }

        var valueOperation = invocation.Arguments[1].Value;
        var member = evidence.Resolve(fieldReference.Field);
        var bodyKey = GetBodyKey(invocation, body);
        var location = invocation.Syntax.GetLocation();

        if (evidence.IsCandidate(member))
        {
            evidence.AddWrite((
                member,
                GetConstantBool(valueOperation),
                bodyKey,
                location,
                IsInternal: true));
            return;
        }

        if (!evidence.ContainsNullableCandidate(fieldReference.Field))
        {
            return;
        }

        evidence.AddNullableWrite(new NullableWrite(
            evidence.ResolveNullable(fieldReference.Field),
            IsNullConstant(valueOperation),
            bodyKey,
            location));
    }

    private static IFieldReferenceOperation? GetWrittenField(
        IInvocationOperation invocation,
        INamedTypeSymbol? interlockedType,
        INamedTypeSymbol? volatileType)
    {
        var method = invocation.TargetMethod;
        if (!(IsMethodOf(method, interlockedType, "Exchange")
              || IsMethodOf(method, interlockedType, "CompareExchange")
              || IsMethodOf(method, volatileType, "Write"))
            || invocation.Arguments.Length < MinWriteArguments
            || invocation.Arguments[0].Value is not IFieldReferenceOperation fieldReference
            || fieldReference.Instance is not IInstanceReferenceOperation
            {
                ReferenceKind: InstanceReferenceKind.ContainingTypeInstance
            })
        {
            return null;
        }

        return fieldReference;
    }

    private static bool IsMethodOf(IMethodSymbol method, INamedTypeSymbol? owner, string name)
    {
        return owner is not null
               && SymbolEqualityComparer.Default.Equals(method.ContainingType, owner)
               && string.Equals(method.Name, name, StringComparison.Ordinal);
    }

    private static ReadEvidence[] ResolveReads(
        TypeEvidence evidence,
        ConcurrentDictionary<ILocalSymbol, RefAlias> aliases)
    {
        var records = evidence.GetReads();
        var resolved = new ReadEvidence[records.Length];

        for (var index = 0; index < records.Length; index++)
        {
            resolved[index] = ResolveRead(records[index], evidence, aliases);
        }

        return resolved;
    }

    private static ReadEvidence ResolveRead(
        ReadRecord record,
        TypeEvidence evidence,
        ConcurrentDictionary<ILocalSymbol, RefAlias> aliases)
    {
        var members = new HashSet<ISymbol>(record.Members, SymbolEqualityComparer.Default);
        var negated = new HashSet<ISymbol>(record.Negated, SymbolEqualityComparer.Default);

        foreach (var local in record.LocalMembers)
        {
            if (ResolveLocalMember(local, evidence, aliases) is { } member)
            {
                _ = members.Add(member);
                if (record.LocalNegated.Contains(local))
                {
                    _ = negated.Add(member);
                }
            }
        }

        return new ReadEvidence([.. members], [.. negated], record.Nullable, record.Location);
    }

    private static ISymbol? ResolveLocalMember(
        ILocalSymbol local,
        TypeEvidence evidence,
        ConcurrentDictionary<ILocalSymbol, RefAlias> aliases)
    {
        if (!aliases.TryGetValue(local, out var alias)
            || alias.Ambiguous
            || !SymbolEqualityComparer.Default.Equals(alias.Evidence.Type, evidence.Type)
            || !evidence.IsCandidate(alias.Member))
        {
            return null;
        }

        return alias.Member;
    }

    private static void ResolveDeferredWrites(
        ConcurrentDictionary<ILocalSymbol, RefAlias> aliases,
        ConcurrentQueue<DeferredWrite> deferredWrites)
    {
        foreach (var deferred in deferredWrites)
        {
            if (aliases.TryGetValue(deferred.Local, out var alias))
            {
                AddAliasWrite(
                    alias,
                    deferred.Value,
                    deferred.IsNull,
                    deferred.Body,
                    deferred.Location,
                    deferred.ContainingType);
            }
        }
    }
}
