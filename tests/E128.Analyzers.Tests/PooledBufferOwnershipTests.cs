using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class PooledBufferOwnershipTests
{
    [Theory]
    [InlineData("Observe(buffer);")]
    [InlineData("Action observe = () => _ = buffer.Length;")]
    [InlineData("buffer = new byte[16];")]
    [Trait("Category", "CI")]
    public Task ReturnFix_DeclinesWhenOwnershipIsNotProven(string use)
    {
        return CodeFixTestRunner.NoFixAsync<PooledBufferLeakAnalyzer, PooledBufferReturnCodeFixProvider>($$"""
            using System;
            using System.Buffers;
            class C
            {
                static void Observe(byte[] value) { }
                void M()
                {
                    var buffer = {|E128270:ArrayPool<byte>.Shared.Rent(32)|};
                    {{use}}
                }
            }
            """);
    }

    [Theory]
    [InlineData("var buffer = {|E128270:pool.Rent(32)|}; pool = ArrayPool<byte>.Shared;")]
    [InlineData("byte[] buffer; Observe(buffer = {|E128270:pool.Rent(32)|});")]
    [InlineData("byte[] buffer = {|E128270:pool.Rent(32)|}, other = new byte[1];")]
    [InlineData("var storage = new byte[1]; ref byte[] buffer = ref storage; buffer = {|E128270:pool.Rent(32)|};")]
    [Trait("Category", "CI")]
    public Task ReturnFix_DeclinesWhenTheAcquisitionDoesNotPreserveOwnership(string statements)
    {
        return CodeFixTestRunner.NoFixAsync<PooledBufferLeakAnalyzer, PooledBufferReturnCodeFixProvider>($$"""
            using System.Buffers;
            class C
            {
                static void Observe(byte[] value) { }
                void M(ArrayPool<byte> pool)
                {
                    {{statements}}
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ZeroingAnalyzer_AcceptsWholeClearOnExplicitCompletionPath()
    {
        return AnalyzerTestRunner.VerifyAsync<PooledBufferZeroingAnalyzer>("""
            using System.Buffers;
            using System.Security.Cryptography;
            class C
            {
                void M(byte[] buffer, bool completed)
                {
                    if (completed)
                    {
                        CryptographicOperations.ZeroMemory(buffer);
                        ArrayPool<byte>.Shared.Return(buffer);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ZeroingAnalyzer_RejectsClearSeparatedFromReturnOnCompletionPath()
    {
        return AnalyzerTestRunner.VerifyAsync<PooledBufferZeroingAnalyzer>("""
            using System.Buffers;
            using System.Security.Cryptography;
            class C
            {
                void M(byte[] buffer, bool completed)
                {
                    if (completed)
                    {
                        CryptographicOperations.ZeroMemory(buffer);
                        buffer[0] = 1;
                        {|E128110:ArrayPool<byte>.Shared.Return(buffer)|};
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ZeroingFix_DeclinesWhenTheElementTypeContainsReferences()
    {
        return CodeFixTestRunner.NoFixAsync<PooledBufferZeroingAnalyzer, PooledBufferZeroingCodeFixProvider>("""
            using System.Buffers;
            class C
            {
                void M(string[] buffer)
                {
                    try { }
                    finally { {|E128110:ArrayPool<string>.Shared.Return(buffer)|}; }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ZeroingFix_ClearsTheWholeUnmanagedArray()
    {
        return CodeFixTestRunner.RunAsync<PooledBufferZeroingAnalyzer, PooledBufferZeroingCodeFixProvider>(
            """
            using System.Buffers;
            using System.Security.Cryptography;
            class C
            {
                void M(char[] buffer)
                {
                    try { }
                    finally
                    {
                        {|E128110:ArrayPool<char>.Shared.Return(buffer)|};
                    }
                }
            }
            """,
            """
            using System.Buffers;
            using System.Security.Cryptography;
            class C
            {
                void M(char[] buffer)
                {
                    try { }
                    finally
                    {
                        CryptographicOperations.ZeroMemory(System.Runtime.InteropServices.MemoryMarshal.AsBytes(System.MemoryExtensions.AsSpan(buffer)));
                        ArrayPool<char>.Shared.Return(buffer);
                    }
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }
}
