using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class StaticIvOrNonceAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheIvIsALiteralByteArray()
    {
        return AnalyzerTestRunner.VerifyAsync<StaticIvOrNonceAnalyzer>("""
                           using System.Security.Cryptography;

                           class C
                           {
                               void M(Aes aes)
                               {
                                   aes.IV = {|E128296:new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16 }|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheIvIsABase64Literal()
    {
        return AnalyzerTestRunner.VerifyAsync<StaticIvOrNonceAnalyzer>("""
                           using System;
                           using System.Security.Cryptography;

                           class C
                           {
                               void M(Aes aes)
                               {
                                   aes.IV = {|E128296:Convert.FromBase64String("AAECAwQFBgcICQoLDA0ODw==")|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheIvIsAStaticField()
    {
        return AnalyzerTestRunner.VerifyAsync<StaticIvOrNonceAnalyzer>("""
                           using System.Security.Cryptography;

                           class C
                           {
                               static readonly byte[] Iv = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16 };

                               void M(Aes aes)
                               {
                                   aes.IV = {|E128296:Iv|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheNonceIsALiteralByteArray()
    {
        return AnalyzerTestRunner.VerifyAsync<StaticIvOrNonceAnalyzer>("""
                           using System;
                           using System.Security.Cryptography;

                           class C
                           {
                               void M(AesGcm aesGcm)
                               {
                                   var plaintext = new byte[4];
                                   var ciphertext = new byte[4];
                                   var tag = new byte[16];
                                   aesGcm.Encrypt({|E128296:new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 }|}, plaintext, ciphertext, tag);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheIvIsRandom()
    {
        return AnalyzerTestRunner.VerifyAsync<StaticIvOrNonceAnalyzer>("""
                           using System.Security.Cryptography;

                           class C
                           {
                               void M(Aes aes)
                               {
                                   aes.IV = RandomNumberGenerator.GetBytes(16);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheIvIsAParameter()
    {
        return AnalyzerTestRunner.VerifyAsync<StaticIvOrNonceAnalyzer>("""
                           using System.Security.Cryptography;

                           class C
                           {
                               void M(Aes aes, byte[] iv)
                               {
                                   aes.IV = iv;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheNonceIsAParameter()
    {
        return AnalyzerTestRunner.VerifyAsync<StaticIvOrNonceAnalyzer>("""
                           using System.Security.Cryptography;

                           class C
                           {
                               void M(AesGcm aesGcm, byte[] nonce)
                               {
                                   var plaintext = new byte[4];
                                   var ciphertext = new byte[4];
                                   var tag = new byte[16];
                                   aesGcm.Encrypt(nonce, plaintext, ciphertext, tag);
                               }
                           }
                           """);
    }
}
