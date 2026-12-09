using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Design;

public sealed partial class ImplicitStateMachineAnalyzer
{
    private static TypeEvidence? GetEvidence(
        ConcurrentDictionary<ISymbol, TypeEvidence> evidenceMap,
        INamedTypeSymbol type,
        INamedTypeSymbol? obsoleteAttribute,
        CancellationToken cancellationToken)
    {
        return IsStateAnalyzedType(type)
            ? evidenceMap.GetOrAdd(
                type.OriginalDefinition,
                symbol => CreateEvidence((INamedTypeSymbol)symbol, obsoleteAttribute, cancellationToken))
            : null;
    }

    private static TypeEvidence CreateEvidence(
        INamedTypeSymbol type,
        INamedTypeSymbol? obsoleteAttribute,
        CancellationToken cancellationToken)
    {
        var evidence = new TypeEvidence(type);
        foreach (var member in type.GetMembers())
        {
            if (IsCandidateMember(member, obsoleteAttribute, cancellationToken))
            {
                evidence.AddCandidate(member);
            }
            else if (IsNullableCandidate(member, obsoleteAttribute))
            {
                evidence.AddNullableCandidate(member);
            }
        }

        foreach (var member in type.GetMembers())
        {
            if (member is IPropertySymbol property
                && TryGetForwardedFieldName(property, cancellationToken) is { } name
                && FindField(type, name) is { } field
                && evidence.IsCandidate(field))
            {
                evidence.AddCanonical(property, field);
            }
        }

        return evidence;
    }

    private static IFieldSymbol? FindField(INamedTypeSymbol type, string name)
    {
        foreach (var member in type.GetMembers(name))
        {
            if (member is IFieldSymbol field)
            {
                return field;
            }
        }

        return null;
    }

    private static ISymbol GetBodyKey(IOperation operation, ISymbol containingSymbol)
    {
        for (var current = operation.Parent; current is not null; current = current.Parent)
        {
            if (current is IAnonymousFunctionOperation anonymous)
            {
                return anonymous.Symbol;
            }

            if (current is ILocalFunctionOperation local)
            {
                return local.Symbol;
            }
        }

        return containingSymbol;
    }

    private static bool IsStateAnalyzedType(INamedTypeSymbol type)
    {
        return type.TypeKind is TypeKind.Class or TypeKind.Struct && !type.IsStatic;
    }

    private static bool IsBooleanClusterType(INamedTypeSymbol type)
    {
        return !type.IsRecord && !(type.TypeKind is TypeKind.Struct && type.IsReadOnly);
    }

    private static bool IsCandidateMember(
        ISymbol member,
        INamedTypeSymbol? obsoleteAttribute,
        CancellationToken cancellationToken)
    {
        return !member.IsStatic
               && !HasAttribute(member, obsoleteAttribute)
               && (member switch
               {
                   IFieldSymbol field => IsMutableBoolField(field),
                   IPropertySymbol property => IsMutableBoolAutoProperty(property, cancellationToken),
                   _ => false
               });
    }

    private static bool IsNullableCandidate(ISymbol member, INamedTypeSymbol? obsoleteAttribute)
    {
        if (member.IsStatic || HasAttribute(member, obsoleteAttribute))
        {
            return false;
        }

        var type = member switch
        {
            IFieldSymbol { IsConst: false, IsImplicitlyDeclared: false } field => field.Type,
            IPropertySymbol { IsIndexer: false, IsAbstract: false, IsOverride: false } property
                when property.ExplicitInterfaceImplementations.IsEmpty => property.Type,
            _ => null
        };

        return type is not null
               && (type.IsReferenceType || type.OriginalDefinition.SpecialType is SpecialType.System_Nullable_T);
    }

    private static bool IsMutableBoolField(IFieldSymbol field)
    {
        return !field.IsConst
               && !field.IsReadOnly
               && !field.IsImplicitlyDeclared
               && field.Type.SpecialType is SpecialType.System_Boolean;
    }

    private static bool IsMutableBoolAutoProperty(IPropertySymbol property, CancellationToken cancellationToken)
    {
        return property.Type.SpecialType is SpecialType.System_Boolean
               && !property.IsIndexer
               && !property.IsAbstract
               && !property.IsOverride
               && property.ExplicitInterfaceImplementations.IsEmpty
               && property.SetMethod is { IsInitOnly: false }
               && IsAutoProperty(property, cancellationToken);
    }

    private static bool IsAutoProperty(IPropertySymbol property, CancellationToken cancellationToken)
    {
        if (property.DeclaringSyntaxReferences.Length is 0)
        {
            return false;
        }

        foreach (var reference in property.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax(cancellationToken) is not PropertyDeclarationSyntax declaration
                || declaration.AccessorList is not { } accessors)
            {
                return false;
            }

            foreach (var accessor in accessors.Accessors)
            {
                if (accessor.Body is not null || accessor.ExpressionBody is not null)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static string? TryGetForwardedFieldName(
        IPropertySymbol property,
        CancellationToken cancellationToken)
    {
        if (!IsForwardableProperty(property))
        {
            return null;
        }

        string? forwarded = null;
        foreach (var reference in property.DeclaringSyntaxReferences)
        {
            if (!TryGetAccessorFieldName(reference, cancellationToken, out var name))
            {
                return null;
            }

            if (forwarded is not null && !string.Equals(forwarded, name, StringComparison.Ordinal))
            {
                return null;
            }

            forwarded = name;
        }

        return forwarded;
    }

    private static bool IsForwardableProperty(IPropertySymbol property)
    {
        return !property.IsStatic
               && !property.IsIndexer
               && !property.IsAbstract
               && !property.IsOverride
               && property.ExplicitInterfaceImplementations.IsEmpty
               && property.Type.SpecialType is SpecialType.System_Boolean
               && property.SetMethod is { IsInitOnly: false };
    }

    private static bool TryGetAccessorFieldName(
        SyntaxReference reference,
        CancellationToken cancellationToken,
        out string name)
    {
        name = string.Empty;
        if (reference.GetSyntax(cancellationToken) is not PropertyDeclarationSyntax { AccessorList: { } accessors })
        {
            return false;
        }

        string? getter = null;
        string? setter = null;
        foreach (var accessor in accessors.Accessors)
        {
            if (accessor.IsKind(SyntaxKind.GetAccessorDeclaration))
            {
                getter = GetGetterFieldName(accessor);
                if (getter is null)
                {
                    return false;
                }
            }
            else if (accessor.IsKind(SyntaxKind.SetAccessorDeclaration))
            {
                setter = GetSetterFieldName(accessor);
                if (setter is null)
                {
                    return false;
                }
            }
            else
            {
                return false;
            }
        }

        if (getter is null || setter is null || !string.Equals(getter, setter, StringComparison.Ordinal))
        {
            return false;
        }

        name = getter;
        return true;
    }

    private static string? GetGetterFieldName(AccessorDeclarationSyntax accessor)
    {
        var expression = accessor.ExpressionBody is { } arrow
            ? arrow.Expression
            : FirstReturnedExpression(accessor.Body);

        return GetSimpleMemberName(expression);
    }

    private static string? GetSetterFieldName(AccessorDeclarationSyntax accessor)
    {
        var expression = accessor.ExpressionBody is { } arrow
            ? arrow.Expression
            : FirstStatementExpression(accessor.Body);

        return expression is AssignmentExpressionSyntax assignment
               && assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
               && assignment.Right is IdentifierNameSyntax valueName
               && string.Equals(valueName.Identifier.ValueText, "value", StringComparison.Ordinal)
            ? GetSimpleMemberName(assignment.Left)
            : null;
    }

    private static ExpressionSyntax? FirstReturnedExpression(BlockSyntax? body)
    {
        return body is { Statements.Count: 1 }
               && body.Statements[0] is ReturnStatementSyntax { Expression: { } returned }
            ? returned
            : null;
    }

    private static ExpressionSyntax? FirstStatementExpression(BlockSyntax? body)
    {
        return body is { Statements.Count: 1 }
               && body.Statements[0] is ExpressionStatementSyntax { Expression: { } statement }
            ? statement
            : null;
    }

    private static string? GetSimpleMemberName(ExpressionSyntax? expression)
    {
        return expression switch
        {
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name: IdentifierNameSyntax name } =>
                name.Identifier.ValueText,
            _ => null
        };
    }

    private static bool IsLifecycleBody(ISymbol body)
    {
        return body is IMethodSymbol
        {
            MethodKind: MethodKind.Constructor or MethodKind.StaticConstructor or MethodKind.Destructor
        };
    }

    private static bool IsAccessorBody(ISymbol body)
    {
        return body is IMethodSymbol
        {
            MethodKind: MethodKind.PropertyGet or MethodKind.PropertySet
        };
    }

    private static bool IsLifecycleName(string name)
    {
        foreach (var token in TokenizeName(name))
        {
            foreach (var stem in LifecycleStems)
            {
                if (token.StartsWith(stem, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static IEnumerable<string> TokenizeName(string name)
    {
        var start = -1;
        for (var index = 0; index < name.Length; index++)
        {
            var current = name[index];
            if (!char.IsLetterOrDigit(current))
            {
                if (start >= 0)
                {
                    yield return name.Substring(start, index - start);
                    start = -1;
                }

                continue;
            }

            if (start < 0)
            {
                start = index;
                continue;
            }

            if (char.IsUpper(current) && char.IsLower(name[index - 1]))
            {
                yield return name.Substring(start, index - start);
                start = index;
            }
        }

        if (start < 0)
        {
            yield break;
        }

        yield return name.Substring(start);
    }

    private static bool HasAttribute(ISymbol symbol, INamedTypeSymbol? attributeType)
    {
        if (attributeType is null)
        {
            return false;
        }

        foreach (var attribute in symbol.GetAttributes())
        {
            if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, attributeType))
            {
                return true;
            }
        }

        return false;
    }

    private static bool? GetConstantBool(IOperation operation)
    {
        return operation.ConstantValue is { HasValue: true, Value: bool value } ? value : null;
    }

    private static bool IsNullConstant(IOperation operation)
    {
        var unwrapped = UnwrapConversion(operation);
        return unwrapped is IDefaultValueOperation
               || unwrapped.ConstantValue is { HasValue: true, Value: null };
    }

    private static IOperation UnwrapConversion(IOperation operation)
    {
        var current = operation;
        while (true)
        {
            switch (current)
            {
                case IConversionOperation conversion:
                    current = conversion.Operand;
                    continue;
                case IParenthesizedOperation parenthesized:
                    current = parenthesized.Operand;
                    continue;
                default:
                    return current;
            }
        }
    }

    private static int ReadMinFlags(AnalyzerConfigOptions options)
    {
        return OptionReader.ReadInt(
            options,
            OptionKey,
            DefaultMinFlags,
            minimum: 2);
    }

    private static int ReadMinTransitionBodies(AnalyzerConfigOptions options)
    {
        return OptionReader.ReadInt(
            options,
            MinTransitionBodiesOptionKey,
            DefaultMinTransitionBodies,
            minimum: 1);
    }

    private sealed class WriteStats
    {
        internal bool SawTrue { get; private set; }

        internal bool SawFalse { get; private set; }

        internal bool SawUnknown { get; private set; }

        internal bool IsTwoValued => SawUnknown || (SawTrue && SawFalse);

        internal bool OnlyTrue => SawTrue && !SawFalse && !SawUnknown;

        internal void Add(bool? value)
        {
            if (value is true)
            {
                SawTrue = true;
            }
            else if (value is false)
            {
                SawFalse = true;
            }
            else
            {
                SawUnknown = true;
            }
        }
    }

    private sealed class RefAlias
    {
        private volatile bool _ambiguous;

        internal RefAlias(TypeEvidence evidence, ISymbol member)
        {
            Evidence = evidence;
            Member = member;
        }

        internal TypeEvidence Evidence { get; }

        internal ISymbol Member { get; }

        internal bool Ambiguous => _ambiguous;

        internal static RefAlias Merge(RefAlias existing, TypeEvidence evidence, ISymbol member)
        {
            if (!SymbolEqualityComparer.Default.Equals(existing.Evidence.Type, evidence.Type)
                || !SymbolEqualityComparer.Default.Equals(existing.Member, member))
            {
                existing._ambiguous = true;
            }

            return existing;
        }
    }

    private sealed class CollectedMembers
    {
        internal HashSet<ISymbol> Members { get; } = new(SymbolEqualityComparer.Default);

        internal HashSet<ISymbol> Negated { get; } = new(SymbolEqualityComparer.Default);

        internal HashSet<ISymbol> Nullable { get; } = new(SymbolEqualityComparer.Default);

        internal HashSet<ILocalSymbol> LocalMembers { get; } = new(SymbolEqualityComparer.Default);

        internal HashSet<ILocalSymbol> LocalNegated { get; } = new(SymbolEqualityComparer.Default);
    }

    private sealed class ReadEvidence
    {
        internal ReadEvidence(
            ImmutableArray<ISymbol> members,
            ImmutableArray<ISymbol> negated,
            ImmutableArray<ISymbol> nullable,
            Location location)
        {
            Members = members;
            Negated = negated;
            Nullable = nullable;
            Location = location;
        }

        internal ImmutableArray<ISymbol> Members { get; }

        internal ImmutableArray<ISymbol> Negated { get; }

        internal ImmutableArray<ISymbol> Nullable { get; }

        internal Location Location { get; }
    }

    private sealed class ReadRecord
    {
        internal ReadRecord(
            ImmutableArray<ISymbol> members,
            ImmutableArray<ISymbol> negated,
            ImmutableArray<ISymbol> nullable,
            ImmutableArray<ILocalSymbol> localMembers,
            ImmutableArray<ILocalSymbol> localNegated,
            Location location)
        {
            Members = members;
            Negated = negated;
            Nullable = nullable;
            LocalMembers = localMembers;
            LocalNegated = localNegated;
            Location = location;
        }

        internal ImmutableArray<ISymbol> Members { get; }

        internal ImmutableArray<ISymbol> Negated { get; }

        internal ImmutableArray<ISymbol> Nullable { get; }

        internal ImmutableArray<ILocalSymbol> LocalMembers { get; }

        internal ImmutableArray<ILocalSymbol> LocalNegated { get; }

        internal Location Location { get; }
    }

    private sealed class NullableWrite
    {
        internal NullableWrite(ISymbol member, bool isNull, ISymbol body, Location location)
        {
            Member = member;
            IsNull = isNull;
            Body = body;
            Location = location;
        }

        internal ISymbol Member { get; }

        internal bool IsNull { get; }

        internal ISymbol Body { get; }

        internal Location Location { get; }
    }

    private sealed class UnionRead
    {
        internal UnionRead(ISymbol nullable, ISymbol @bool, Location location)
        {
            Nullable = nullable;
            Bool = @bool;
            Location = location;
        }

        internal ISymbol Nullable { get; }

        internal ISymbol Bool { get; }

        internal Location Location { get; }
    }

    private sealed class DeferredWrite
    {
        internal DeferredWrite(
            ILocalSymbol local,
            bool? value,
            bool isNull,
            ISymbol body,
            Location location,
            INamedTypeSymbol containingType)
        {
            Local = local;
            Value = value;
            IsNull = isNull;
            Body = body;
            Location = location;
            ContainingType = containingType;
        }

        internal ILocalSymbol Local { get; }

        internal bool? Value { get; }

        internal bool IsNull { get; }

        internal ISymbol Body { get; }

        internal Location Location { get; }

        internal INamedTypeSymbol ContainingType { get; }
    }

    private sealed class StateFinding
    {
        internal StateFinding(
            string kind,
            ImmutableArray<string> names,
            int count,
            Location? firstLocation,
            Location? secondLocation)
        {
            Kind = kind;
            Names = names;
            Count = count;
            FirstLocation = firstLocation;
            SecondLocation = secondLocation;
        }

        internal string Kind { get; }

        internal ImmutableArray<string> Names { get; }

        internal int Count { get; }

        internal Location? FirstLocation { get; }

        internal Location? SecondLocation { get; }
    }

    private sealed class TypeEvidence
    {
        private readonly ConcurrentDictionary<ISymbol, byte> _candidates =
            new(SymbolEqualityComparer.Default);

        private readonly ConcurrentDictionary<ISymbol, byte> _nullableCandidates =
            new(SymbolEqualityComparer.Default);

        private readonly ConcurrentQueue<(
            ISymbol Member,
            bool? Value,
            ISymbol Body,
            Location Location,
            bool IsInternal)> _writes = new();

        private readonly ConcurrentQueue<NullableWrite> _nullableWrites = new();

        private readonly ConcurrentQueue<ReadRecord> _reads = new();

        private readonly ConcurrentQueue<UnionRead> _unionReads = new();

        private readonly Dictionary<ISymbol, ISymbol> _canonical = new(SymbolEqualityComparer.Default);

        private int _hasInternalWrite;

        internal TypeEvidence(INamedTypeSymbol type)
        {
            Type = type;
        }

        internal INamedTypeSymbol Type { get; }

        internal bool HasCandidates => !_candidates.IsEmpty;

        internal bool HasNullableCandidates => !_nullableCandidates.IsEmpty;

        internal bool HasStateCandidates => HasCandidates || HasNullableCandidates;

        internal bool HasInternalWrite => Volatile.Read(ref _hasInternalWrite) is not 0;

        internal ImmutableArray<ISymbol> GetCandidates()
        {
            return [.. _candidates.Keys];
        }

        internal (ISymbol Member, bool? Value, ISymbol Body, Location Location, bool IsInternal)[] GetWrites()
        {
            return [.. _writes];
        }

        internal NullableWrite[] GetNullableWrites()
        {
            return [.. _nullableWrites];
        }

        internal ReadRecord[] GetReads()
        {
            return [.. _reads];
        }

        internal UnionRead[] GetUnionReads()
        {
            return [.. _unionReads];
        }

        internal void AddCandidate(ISymbol candidate)
        {
            _ = _candidates.TryAdd(candidate, 0);
        }

        internal void AddNullableCandidate(ISymbol candidate)
        {
            _ = _nullableCandidates.TryAdd(candidate, 0);
        }

        internal void AddCanonical(ISymbol property, ISymbol field)
        {
            _canonical[property] = field;
        }

        internal ISymbol Resolve(ISymbol member)
        {
            return _canonical.TryGetValue(member, out var canonical) ? canonical : member;
        }

        internal ISymbol ResolveNullable(ISymbol member)
        {
            return _nullableCandidates.ContainsKey(member) || !_nullableCandidates.ContainsKey(member.OriginalDefinition)
                ? member
                : member.OriginalDefinition;
        }

        internal bool IsCandidate(ISymbol candidate)
        {
            return _candidates.ContainsKey(candidate);
        }

        internal bool ContainsNullableCandidate(ISymbol candidate)
        {
            return _nullableCandidates.ContainsKey(candidate)
                   || _nullableCandidates.ContainsKey(candidate.OriginalDefinition);
        }

        internal void AddWrite((
            ISymbol Member,
            bool? Value,
            ISymbol Body,
            Location Location,
            bool IsInternal) record)
        {
            if (record.IsInternal)
            {
                Volatile.Write(ref _hasInternalWrite, 1);
            }

            _writes.Enqueue(record);
        }

        internal void AddNullableWrite(NullableWrite record)
        {
            _nullableWrites.Enqueue(record);
        }

        internal void AddRead(ReadRecord record)
        {
            _reads.Enqueue(record);
        }

        internal void AddUnionRead(UnionRead record)
        {
            _unionReads.Enqueue(record);
        }
    }
}
