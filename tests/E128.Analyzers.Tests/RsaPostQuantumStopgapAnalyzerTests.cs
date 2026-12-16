using System.Linq;
using System.Threading.Tasks;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class RsaPostQuantumStopgapAnalyzerTests
{
    private static string Snippet(string call)
    {
        return $$"""
                 using System;
                 using System.IO;
                 using System.Security.Cryptography;
                 class C
                 {
                     void M(RSA rsa, byte[] data, byte[] hash)
                     {
                         _ = {{call}};
                     }
                 }
                 """;
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("rsa.Encrypt(data, RSAEncryptionPadding.OaepSHA256)")]
    [InlineData("rsa.TryEncrypt(data, data, RSAEncryptionPadding.OaepSHA256, out _)")]
    [InlineData("rsa.EncryptValue(data)")]
    public Task Reports_WhenEncryptingAndMLKemIsAvailable(string call)
    {
        return AnalyzerTestRunner.VerifyAsync<RsaPostQuantumStopgapAnalyzer>(Snippet("{|E128379:" + call + "|}"));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("rsa.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pss)")]
    [InlineData("rsa.TrySignData(data, data, HashAlgorithmName.SHA256, RSASignaturePadding.Pss, out _)")]
    [InlineData("rsa.SignHash(hash, HashAlgorithmName.SHA256, RSASignaturePadding.Pss)")]
    [InlineData("rsa.TrySignHash(hash, hash, HashAlgorithmName.SHA256, RSASignaturePadding.Pss, out _)")]
    public Task Reports_WhenSigningAndMLDsaIsAvailable(string call)
    {
        return AnalyzerTestRunner.VerifyAsync<RsaPostQuantumStopgapAnalyzer>(Snippet("{|E128379:" + call + "|}"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSubclassOverrideReachesFrameworkRsa()
    {
        return AnalyzerTestRunner.VerifyAsync<RsaPostQuantumStopgapAnalyzer>("""
            using System.Security.Cryptography;

            sealed class Decorator : RSA
            {
                private readonly RSA _inner = RSA.Create(3072);
                public override RSAParameters ExportParameters(bool includePrivateParameters) => _inner.ExportParameters(includePrivateParameters);
                public override void ImportParameters(RSAParameters parameters) => _inner.ImportParameters(parameters);
                public override byte[] Encrypt(byte[] data, RSAEncryptionPadding padding) => {|E128379:base.Encrypt(data, padding)|};
            }

            class C
            {
                void M(Decorator decorator, byte[] data)
                {
                    _ = {|E128379:decorator.Encrypt(data, RSAEncryptionPadding.OaepSHA256)|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenDecryptingVerifyingOrManagingKeys()
    {
        return AnalyzerTestRunner.VerifyAsync<RsaPostQuantumStopgapAnalyzer>("""
            using System.Security.Cryptography;

            class C
            {
                void M(RSA rsa, byte[] data, byte[] hash, RSAParameters parameters, RSASignaturePadding padding)
                {
                    _ = rsa.Decrypt(data, RSAEncryptionPadding.OaepSHA256);
                    _ = rsa.VerifyData(data, data, HashAlgorithmName.SHA256, padding);
                    _ = rsa.VerifyHash(hash, data, HashAlgorithmName.SHA256, padding);
                    _ = rsa.ExportParameters(true);
                    rsa.ImportParameters(parameters);
                    _ = RSA.Create(3072);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheTypeIsNotFrameworkRsa()
    {
        return AnalyzerTestRunner.VerifyAsync<RsaPostQuantumStopgapAnalyzer>("""
            class FakeRsa
            {
                public byte[] Encrypt(byte[] data, object padding) => data;
                public byte[] SignData(byte[] data, object hash) => data;
            }

            class C
            {
                void M(FakeRsa rsa, byte[] data)
                {
                    _ = rsa.Encrypt(data, null);
                    _ = rsa.SignData(data, null);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Descriptor_IsAnEnabledError()
    {
        var descriptor = new RsaPostQuantumStopgapAnalyzer().SupportedDiagnostics.Single();

        Assert.Equal("E128379", descriptor.Id);
        Assert.Equal("E128-Security", descriptor.Category);
        Assert.Equal(DiagnosticSeverity.Error, descriptor.DefaultSeverity);
        Assert.True(descriptor.IsEnabledByDefault);
    }
}
