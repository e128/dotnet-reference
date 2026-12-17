using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class StackAllocBitConverterRoundTripAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenBitConverterWritesAndReadsStackBuffer()
    {
        return AnalyzerTestRunner.VerifyAsync<StackAllocBitConverterRoundTripAnalyzer>("""
            using System;

            class C
            {
                long M(long value)
                {
                    Span<byte> buffer = {|E128406:stackalloc byte[8]|};
                    BitConverter.TryWriteBytes(buffer, value);
                    return BitConverter.ToInt64(buffer);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenBinaryPrimitivesWritesAndReadsStackBuffer()
    {
        return AnalyzerTestRunner.VerifyAsync<StackAllocBitConverterRoundTripAnalyzer>("""
            using System;
            using System.Buffers.Binary;

            class C
            {
                long M(long value)
                {
                    Span<byte> buffer = {|E128406:stackalloc byte[8]|};
                    BinaryPrimitives.WriteInt64LittleEndian(buffer, value);
                    return BinaryPrimitives.ReadInt64LittleEndian(buffer);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenArgumentsUseSlices()
    {
        return AnalyzerTestRunner.VerifyAsync<StackAllocBitConverterRoundTripAnalyzer>("""
            using System;

            class C
            {
                long M(long value)
                {
                    Span<byte> buffer = {|E128406:stackalloc byte[16]|};
                    BitConverter.TryWriteBytes(buffer[..8], value);
                    return BitConverter.ToInt64(buffer[8..]);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenBufferIsOnlyWritten()
    {
        return AnalyzerTestRunner.VerifyAsync<StackAllocBitConverterRoundTripAnalyzer>("""
            using System;

            class C
            {
                byte M(long value)
                {
                    Span<byte> buffer = stackalloc byte[8];
                    BitConverter.TryWriteBytes(buffer, value);
                    return buffer[0];
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenBufferIsOnlyRead()
    {
        return AnalyzerTestRunner.VerifyAsync<StackAllocBitConverterRoundTripAnalyzer>("""
            using System;

            class C
            {
                long M()
                {
                    Span<byte> buffer = stackalloc byte[8];
                    return BitConverter.ToInt64(buffer);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenBufferIsAnArray()
    {
        return AnalyzerTestRunner.VerifyAsync<StackAllocBitConverterRoundTripAnalyzer>("""
            using System;

            class C
            {
                long M(long value)
                {
                    var buffer = new byte[8];
                    BitConverter.TryWriteBytes(buffer, value);
                    return BitConverter.ToInt64(buffer);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenWriteAndReadUseDifferentBuffers()
    {
        return AnalyzerTestRunner.VerifyAsync<StackAllocBitConverterRoundTripAnalyzer>("""
            using System;

            class C
            {
                long M(long value)
                {
                    Span<byte> writes = stackalloc byte[8];
                    Span<byte> reads = stackalloc byte[8];
                    BitConverter.TryWriteBytes(writes, value);
                    return BitConverter.ToInt64(reads);
                }
            }
            """);
    }
}
