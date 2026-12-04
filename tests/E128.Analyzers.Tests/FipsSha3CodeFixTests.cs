using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class FipsSha3CodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<FipsSha3Analyzer, Sha3FamilyCodeFixProvider>(source, fixedCode);
    }

    private static Task VerifyNoFixAsync(string code)
    {
        return CodeFixTestRunner.NoFixAsync<FipsSha3Analyzer, Sha3FamilyCodeFixProvider>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_MapsTheSha3TypeToSha2()
    {
        return VerifyFixAsync(
            """
            using System.Security.Cryptography;
            class C
            {
                byte[] M(byte[] data)
                {
                    return {|E128150:SHA3_256.HashData(data)|};
                }
            }
            """,
            """
            using System.Security.Cryptography;
            class C
            {
                byte[] M(byte[] data)
                {
                    return SHA256.HashData(data);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_MapsTheHmacSha3TypeToSha2()
    {
        return VerifyFixAsync(
            """
            using System.Security.Cryptography;
            class C
            {
                byte[] M(byte[] key, byte[] data)
                {
                    return {|E128150:HMACSHA3_256.HashData(key, data)|};
                }
            }
            """,
            """
            using System.Security.Cryptography;
            class C
            {
                byte[] M(byte[] key, byte[] data)
                {
                    return HMACSHA256.HashData(key, data);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_MapsTheOaepSha3PaddingToSha2()
    {
        return VerifyFixAsync(
            """
            using System.Security.Cryptography;
            class C
            {
                RSAEncryptionPadding M()
                {
                    return {|E128150:RSAEncryptionPadding.OaepSHA3_256|};
                }
            }
            """,
            """
            using System.Security.Cryptography;
            class C
            {
                RSAEncryptionPadding M()
                {
                    return RSAEncryptionPadding.OaepSHA256;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_MapsAStoredHashName()
    {
        return VerifyFixAsync(
            """
            using System.Security.Cryptography;
            class C
            {
                void M()
                {
                    HashAlgorithmName name = default;
                    {|E128150:name = HashAlgorithmName.SHA3_256|};
                }
            }
            """,
            """
            using System.Security.Cryptography;
            class C
            {
                void M()
                {
                    HashAlgorithmName name = default;
                    name = HashAlgorithmName.SHA256;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_ForShake()
    {
        return VerifyNoFixAsync("""
                                using System.Security.Cryptography;
                                class C
                                {
                                    Shake128 M()
                                    {
                                        return {|E128150:new Shake128()|};
                                    }
                                }
                                """);
    }
}
