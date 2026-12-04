using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class PooledBufferLeakCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<PooledBufferLeakAnalyzer, PooledBufferReturnCodeFixProvider>(source, fixedCode);
    }

    private static Task VerifyNoFixAsync(string code)
    {
        return CodeFixTestRunner.NoFixAsync<PooledBufferLeakAnalyzer, PooledBufferReturnCodeFixProvider>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_WrapsTheRentAndReturnsInFinally()
    {
        return VerifyFixAsync(
            """
            using System.Buffers;
            class C
            {
                void M()
                {
                    var buffer = {|E128270:ArrayPool<byte>.Shared.Rent(32)|};
                    buffer[0] = 1;
                }
            }
            """,
            """
            using System.Buffers;
            using System.Security.Cryptography;

            class C
            {
                void M()
                {
                    var buffer = ArrayPool<byte>.Shared.Rent(32);
                    try
                    {
                        buffer[0] = 1;
                    }
                    finally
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
    public Task CodeFix_WrapsAnAssignmentRent()
    {
        return VerifyFixAsync(
            """
            using System.Buffers;
            class C
            {
                void M()
                {
                    byte[] buffer;
                    buffer = {|E128270:ArrayPool<byte>.Shared.Rent(32)|};
                    buffer[0] = 1;
                }
            }
            """,
            """
            using System.Buffers;
            using System.Security.Cryptography;

            class C
            {
                void M()
                {
                    byte[] buffer;
                    buffer = ArrayPool<byte>.Shared.Rent(32);
                    try
                    {
                        buffer[0] = 1;
                    }
                    finally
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
    public Task NoFix_WhenAGotoCrossesTheWrappedRegion()
    {
        return VerifyNoFixAsync("""
                                using System.Buffers;
                                class C
                                {
                                    void M(bool jump)
                                    {
                                        var buffer = {|E128270:ArrayPool<byte>.Shared.Rent(32)|};
                                        if (jump)
                                        {
                                            goto skip;
                                        }

                                        buffer[0] = 1;
                                        skip:
                                        buffer[1] = 2;
                                    }
                                }
                                """);
    }
}
