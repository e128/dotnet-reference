using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.CodeAnalysis;

namespace E128.Analyzers.Performance;

internal static class LargeStructSize
{
    private const int MinByValueSize = 16;
    private const int MaxMeasuredSize = 128;
    private const int PointerSize = 8;
    private const int MaxDepth = 16;
    private const int ByteSize = 1;
    private const int ShortSize = 2;
    private const int IntSize = 4;
    private const int LongSize = 8;
    private const int SixteenByteSize = 16;
    private const int NullableTagSize = 4;

    internal static INamedTypeSymbol? GetMeasurableStruct(ITypeSymbol type)
    {
        var candidate = TypeSymbols.UnwrapNullable(type);
        if (candidate is not INamedTypeSymbol named
            || !IsMeasurableShape(named)
            || named.DeclaringSyntaxReferences.IsEmpty && !IsKnownMetadataType(named))
        {
            return null;
        }

        return named;
    }

    internal static bool IsKnownMetadataType(INamedTypeSymbol type)
    {
        return type.SpecialType is SpecialType.System_Decimal
               || TypeSymbols.IsNamed(type, "Guid", "System")
               || TypeSymbols.IsNamed(type, "Int128", "System")
               || TypeSymbols.IsNamed(type, "UInt128", "System");
    }

    internal static int GetSize(ITypeSymbol type, INamedTypeSymbol? inlineArray)
    {
        return GetSize(type, inlineArray, new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default), 0);
    }

    private static bool IsMeasurableShape(INamedTypeSymbol named)
    {
        return named.IsValueType
               && named.SpecialType is not SpecialType.System_Void
               && named.TypeKind is not TypeKind.Enum
               && !named.IsRefLikeType
               && !named.IsTupleType
               && !IsExcludedNamespace(named)
               && !IsExplicitLayout(named);
    }

    private static bool IsExcludedNamespace(INamedTypeSymbol type)
    {
        var ns = type.ContainingNamespace?.ToDisplayString() ?? string.Empty;
        return ns.StartsWith("System.Runtime.Intrinsics", StringComparison.Ordinal)
               || ns.StartsWith("System.Numerics", StringComparison.Ordinal);
    }

    private static bool IsExplicitLayout(INamedTypeSymbol type)
    {
        foreach (var attribute in type.GetAttributes())
        {
            if (attribute.AttributeClass is { } attributeClass
                && TypeSymbols.IsNamed(attributeClass, "StructLayoutAttribute", "System.Runtime.InteropServices")
                && attribute.ConstructorArguments.Length is 1
                && attribute.ConstructorArguments[0].Value is int layoutKind
                && layoutKind == (int)LayoutKind.Explicit)
            {
                return true;
            }
        }

        return false;
    }

    private static int GetSize(
        ITypeSymbol type,
        INamedTypeSymbol? inlineArray,
        HashSet<INamedTypeSymbol> visited,
        int depth)
    {
        if (depth > MaxDepth)
        {
            return MinByValueSize + 1;
        }

        if (GetShallowSize(type, inlineArray, visited, depth) is { } shallowSize)
        {
            return shallowSize;
        }

        if (type is not INamedTypeSymbol named || named.IsReferenceType || !visited.Add(named))
        {
            return PointerSize;
        }

        try
        {
            return TryGetInlineArraySize(named, inlineArray, visited, depth, out var inlineArraySize)
                ? inlineArraySize
                : GetFieldSize(named, inlineArray, visited, depth);
        }
        finally
        {
            _ = visited.Remove(named);
        }
    }

    private static int? GetShallowSize(
        ITypeSymbol type,
        INamedTypeSymbol? inlineArray,
        HashSet<INamedTypeSymbol> visited,
        int depth)
    {
        if (type is IArrayTypeSymbol or IPointerTypeSymbol or IFunctionPointerTypeSymbol)
        {
            return PointerSize;
        }

        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable
            && nullable.TypeArguments.Length is 1)
        {
            return GetSize(nullable.TypeArguments[0], inlineArray, visited, depth + 1) + NullableTagSize;
        }

        var intrinsicSize = GetIntrinsicSize(type);
        if (intrinsicSize > 0)
        {
            return intrinsicSize;
        }

        return type.TypeKind is TypeKind.Enum
               && type is INamedTypeSymbol { EnumUnderlyingType: { } underlying }
            ? GetSize(underlying, inlineArray, visited, depth + 1)
            : null;
    }

    private static int GetIntrinsicSize(ITypeSymbol type)
    {
        var primitiveSize = GetPrimitiveSize(type.SpecialType);
        if (primitiveSize > 0)
        {
            return primitiveSize;
        }

        return type is INamedTypeSymbol named && IsKnownMetadataType(named) ? SixteenByteSize : 0;
    }

    private static int GetPrimitiveSize(SpecialType specialType)
    {
        if (specialType is SpecialType.System_Boolean or SpecialType.System_Byte or SpecialType.System_SByte)
        {
            return ByteSize;
        }

        if (specialType is SpecialType.System_Char or SpecialType.System_Int16 or SpecialType.System_UInt16)
        {
            return ShortSize;
        }

        if (specialType is SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Single)
        {
            return IntSize;
        }

        return GetWideSize(specialType);
    }

    private static int GetWideSize(SpecialType specialType)
    {
        if (specialType is SpecialType.System_Int64 or SpecialType.System_UInt64 or SpecialType.System_Double)
        {
            return LongSize;
        }

        if (specialType is SpecialType.System_Decimal)
        {
            return SixteenByteSize;
        }

        return specialType is SpecialType.System_IntPtr
            or SpecialType.System_UIntPtr
            or SpecialType.System_String
            or SpecialType.System_Object
            ? PointerSize
            : 0;
    }

    private static int GetFieldSize(
        INamedTypeSymbol type,
        INamedTypeSymbol? inlineArray,
        HashSet<INamedTypeSymbol> visited,
        int depth)
    {
        var total = 0;
        foreach (var member in type.GetMembers())
        {
            if (member is not IFieldSymbol { IsStatic: false } field)
            {
                continue;
            }

            var fieldSize = field.FixedSize > 1 && field.Type is IPointerTypeSymbol pointer
                ? GetSize(pointer.PointedAtType, inlineArray, visited, depth + 1) * field.FixedSize
                : GetSize(field.Type, inlineArray, visited, depth + 1);

            total += fieldSize;
            if (total > MaxMeasuredSize)
            {
                return total;
            }
        }

        return total;
    }

    private static IFieldSymbol? FirstInstanceField(INamedTypeSymbol type)
    {
        foreach (var member in type.GetMembers())
        {
            if (member is IFieldSymbol field && !field.IsStatic)
            {
                return field;
            }
        }

        return null;
    }

    private static bool TryGetInlineArraySize(
        INamedTypeSymbol type,
        INamedTypeSymbol? inlineArray,
        HashSet<INamedTypeSymbol> visited,
        int depth,
        out int size)
    {
        size = 0;
        if (inlineArray is null)
        {
            return false;
        }

        foreach (var attribute in type.GetAttributes())
        {
            if (!SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, inlineArray)
                || attribute.ConstructorArguments.Length is not 1
                || attribute.ConstructorArguments[0].Value is not int count
                || count <= 0)
            {
                continue;
            }

            var element = FirstInstanceField(type);
            if (element is null)
            {
                return false;
            }

            size = GetSize(element.Type, inlineArray, visited, depth + 1) * count;
            return true;
        }

        return false;
    }
}
