using System.Linq;
using System.Threading.Tasks;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class UnzeroedSecretBufferAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<UnzeroedSecretBufferAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenRandomKeyReachesHashData()
    {
        return VerifyAsync("""
            using System.Security.Cryptography;

            public static class Signer
            {
                public static byte[] Sign(byte[] data)
                {
                    var {|E128381:key|} = RandomNumberGenerator.GetBytes(32);
                    return HMACSHA256.HashData(key, data);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenRandomKeyReachesHmacConstructor()
    {
        return VerifyAsync("""
            using System.Security.Cryptography;

            class C
            {
                byte[] M(byte[] data)
                {
                    var {|E128381:key|} = RandomNumberGenerator.GetBytes(32);
                    using var hmac = new HMACSHA512(key);
                    return hmac.ComputeHash(data);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenRandomKeyReachesAesGcmConstructor()
    {
        return VerifyAsync("""
            using System.Security.Cryptography;

            class C
            {
                byte[] M(byte[] data)
                {
                    byte[] {|E128381:key|} = RandomNumberGenerator.GetBytes(32);
                    using var gcm = new AesGcm(key, 16);
                    return data;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenPasswordBytesReachPbkdf2()
    {
        return VerifyAsync("""
            using System.Security.Cryptography;
            using System.Text;

            class C
            {
                byte[] M(string password, byte[] salt)
                {
                    var {|E128381:passwordBytes|} = Encoding.UTF8.GetBytes(password);
                    return Rfc2898DeriveBytes.Pbkdf2(passwordBytes, salt, 600000, HashAlgorithmName.SHA256, 32);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenPrivateKeyExportReachesPbkdf2()
    {
        return VerifyAsync("""
            using System.Security.Cryptography;

            class C
            {
                byte[] M(RSA rsa, byte[] salt)
                {
                    var {|E128381:exported|} = rsa.ExportPkcs8PrivateKey();
                    return Rfc2898DeriveBytes.Pbkdf2(exported, salt, 600000, HashAlgorithmName.SHA256, 32);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenPbkdf2ResultReachesHmac()
    {
        return VerifyAsync("""
            using System.Security.Cryptography;

            class C
            {
                byte[] M(string password, byte[] salt, byte[] data)
                {
                    var {|E128381:derived|} = Rfc2898DeriveBytes.Pbkdf2(password, salt, 600000, HashAlgorithmName.SHA256, 32);
                    return HMACSHA256.HashData(derived, data);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenKeyIsPassedThroughAsSpan()
    {
        return VerifyAsync("""
            using System;
            using System.Security.Cryptography;

            class C
            {
                byte[] M(byte[] data)
                {
                    var {|E128381:key|} = RandomNumberGenerator.GetBytes(32);
                    return HMACSHA256.HashData(key.AsSpan(), data);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenInlineEncodingCreatesTemporaryKey()
    {
        return VerifyAsync("""
            using System.Security.Cryptography;
            using System.Text;

            class C
            {
                HMACSHA512 M(string password)
                {
                    return new HMACSHA512({|E128381:Encoding.UTF8.GetBytes(password)|});
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenKeyIsZeroed()
    {
        return VerifyAsync("""
            using System.Security.Cryptography;

            class C
            {
                byte[] M(byte[] data)
                {
                    var key = RandomNumberGenerator.GetBytes(32);
                    try
                    {
                        return HMACSHA256.HashData(key, data);
                    }
                    finally
                    {
                        CryptographicOperations.ZeroMemory(key);
                    }
                }
            }
            """);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("return key;")]
    [InlineData("_stored = key; return data;")]
    [InlineData("Use(key); return data;")]
    public Task Silent_WhenKeyEscapesOrIsReassigned(string use)
    {
        const string code = """
            using System.Security.Cryptography;

            class C
            {
                private byte[] _stored = System.Array.Empty<byte>();

                static void Use(byte[] value) { }

                byte[] M(byte[] data)
                {
                    var key = RandomNumberGenerator.GetBytes(32);
                    using var hmac = new HMACSHA512(key);
                    BODY
                }
            }
            """;
        return VerifyAsync(code.Replace("BODY", use, System.StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenEncodingTextIsNotSecretNamed()
    {
        return VerifyAsync("""
            using System.Security.Cryptography;
            using System.Text;

            class C
            {
                byte[] M(string text, byte[] data)
                {
                    var bytes = Encoding.UTF8.GetBytes(text);
                    return HMACSHA256.HashData(bytes, data);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLocalIsAssignedFromAnotherSource()
    {
        return VerifyAsync("""
            using System.Security.Cryptography;

            class C
            {
                byte[] M(byte[] data)
                {
                    var key = data;
                    return HMACSHA256.HashData(key, data);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenBufferInspectionDoesNotTransferOwnership()
    {
        return VerifyAsync("""
            using System;
            using System.Security.Cryptography;

            class C
            {
                byte[] M(byte[] data)
                {
                    var {|E128381:key|} = RandomNumberGenerator.GetBytes(32);
                    if (key.LongLength == 0 || key[0] == byte.MaxValue)
                    {
                        return Array.Empty<byte>();
                    }

                    foreach (var value in key)
                    {
                        if (value == 0)
                        {
                            break;
                        }
                    }

                    return HMACSHA256.HashData((ReadOnlySpan<byte>)key, data);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenBufferInspectionNeverReachesACryptographySink()
    {
        return VerifyAsync("""
            using System.Security.Cryptography;

            class C
            {
                int M()
                {
                    var sample = RandomNumberGenerator.GetBytes(32);
                    return sample.Length;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Descriptor_IsInformationalInTheSecurityCategory()
    {
        var descriptor = new UnzeroedSecretBufferAnalyzer().SupportedDiagnostics.Single();

        Assert.Equal("E128381", descriptor.Id);
        Assert.Equal("E128-Security", descriptor.Category);
        Assert.Equal(DiagnosticSeverity.Info, descriptor.DefaultSeverity);
    }
}
