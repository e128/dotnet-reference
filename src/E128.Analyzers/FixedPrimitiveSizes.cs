using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace E128.Analyzers;

/// <summary>
///     The storage sizes of the primitive types whose size does not depend on the platform. A
///     pointer-sized type (<c lang="csharp">nint</c>, <c lang="csharp">nuint</c>, or a pointer) has no row, so each
///     caller decides its own pointer size.
/// </summary>
internal static class FixedPrimitiveSizes
{
    private static readonly ImmutableDictionary<SpecialType, int> Sizes = new Dictionary<SpecialType, int>
    {
        [SpecialType.System_Boolean] = sizeof(bool),
        [SpecialType.System_Byte] = sizeof(byte),
        [SpecialType.System_SByte] = sizeof(sbyte),
        [SpecialType.System_Int16] = sizeof(short),
        [SpecialType.System_UInt16] = sizeof(ushort),
        [SpecialType.System_Char] = sizeof(char),
        [SpecialType.System_Int32] = sizeof(int),
        [SpecialType.System_UInt32] = sizeof(uint),
        [SpecialType.System_Single] = sizeof(float),
        [SpecialType.System_Int64] = sizeof(long),
        [SpecialType.System_UInt64] = sizeof(ulong),
        [SpecialType.System_Double] = sizeof(double),
        [SpecialType.System_Decimal] = sizeof(decimal),
    }.ToImmutableDictionary();

    internal static bool TryGet(SpecialType type, out int size)
    {
        return Sizes.TryGetValue(type, out size);
    }
}
