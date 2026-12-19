using System.Threading.Tasks;
using E128.Analyzers.Unsafe;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class PaddedStructMarshalCopyBranchCoverageTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForEnumFieldsWithInternalAndTrailingGaps()
    {
        return AnalyzerTestRunner.VerifyAsync<PaddedStructMarshalCopyAnalyzer>("""
            using System;
            using System.Runtime.InteropServices;

            enum Kind : ushort { None }

            [StructLayout(LayoutKind.Explicit, Pack = 1, Size = 8)]
            struct Header
            {
                [FieldOffset(0)] public Kind Kind;
                [FieldOffset(4)] public ushort Length;
                public static int Count;
            }

            class C
            {
                void Run()
                {
                    Span<Header> values = default;
                    var bytes = {|E128261:MemoryMarshal.AsBytes(values)|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForOverlappingFieldsAndAnArrayTypedAsArray()
    {
        return AnalyzerTestRunner.VerifyAsync<PaddedStructMarshalCopyAnalyzer>("""
            using System;
            using System.Runtime.InteropServices;

            [StructLayout(LayoutKind.Explicit, Pack = 1, Size = 4)]
            struct Union
            {
                [FieldOffset(0)] public int Whole;
                [FieldOffset(0)] public short Part;
            }

            class C
            {
                void Run()
                {
                    Span<Union> values = default;
                    var bytes = MemoryMarshal.AsBytes(values);
                    Array source = new byte[4];
                    Buffer.BlockCopy(source, 0, new byte[4], 0, 4);
                }
            }
            """);
    }
}
