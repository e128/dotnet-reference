using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class AesGcmTagSizeCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<FipsAesGcmTagSizeAnalyzer, AesGcmTagSizeCodeFixProvider>(source, fixedCode);
    }

    private static Task VerifyNoFixAsync(string code)
    {
        return CodeFixTestRunner.NoFixAsync<FipsAesGcmTagSizeAnalyzer, AesGcmTagSizeCodeFixProvider>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_RaisesThePositionalConstructorTagSize()
    {
        return VerifyFixAsync(
            """
            using System.Security.Cryptography;
            class C
            {
                void M()
                {
                    using var aes = {|E128149:new AesGcm(new byte[16], 12)|};
                }
            }
            """,
            """
            using System.Security.Cryptography;
            class C
            {
                void M()
                {
                    using var aes = new AesGcm(new byte[16], 16);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_RaisesTheNamedConstructorTagSize()
    {
        return VerifyFixAsync(
            """
            using System.Security.Cryptography;
            class C
            {
                void M()
                {
                    using var aes = {|E128149:new AesGcm(key: new byte[16], tagSizeInBytes: 12)|};
                }
            }
            """,
            """
            using System.Security.Cryptography;
            class C
            {
                void M()
                {
                    using var aes = new AesGcm(key: new byte[16], tagSizeInBytes: 16);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ResizesTheTagBufferArgument()
    {
        return VerifyFixAsync(
            """
            using System.Security.Cryptography;
            class C
            {
                void M(AesGcm aes)
                {
                    {|E128149:aes.Encrypt(new byte[12], new byte[1], new byte[1], new byte[12])|};
                }
            }
            """,
            """
            using System.Security.Cryptography;
            class C
            {
                void M(AesGcm aes)
                {
                    aes.Encrypt(new byte[12], new byte[1], new byte[1], new byte[16]);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ResizesTheStackallocTagBuffer()
    {
        return VerifyFixAsync(
            """
            using System.Security.Cryptography;
            class C
            {
                void M(AesGcm aes)
                {
                    {|E128149:aes.Decrypt(new byte[12], new byte[1], stackalloc byte[12], new byte[1])|};
                }
            }
            """,
            """
            using System.Security.Cryptography;
            class C
            {
                void M(AesGcm aes)
                {
                    aes.Decrypt(new byte[12], new byte[1], stackalloc byte[16], new byte[1]);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_ForAComputedBufferSize()
    {
        return VerifyNoFixAsync("""
                                using System.Security.Cryptography;
                                class C
                                {
                                    void M(AesGcm aes, byte[] nonce, byte[] plain, byte[] cipher)
                                    {
                                        const int tagSize = 12;
                                        {|E128149:aes.Encrypt(nonce, plain, cipher, new byte[tagSize])|};
                                    }
                                }
                                """);
    }
}
