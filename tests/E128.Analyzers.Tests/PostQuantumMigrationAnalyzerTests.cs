using System.Threading.Tasks;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class PostQuantumMigrationAnalyzerTests
{
    private static readonly AnalyzerTestOptions Enabled = new() { AnalyzerConfig = ("/.globalconfig", "is_global = true\ndotnet_diagnostic.E128272.severity = suggestion") };

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("rsa.Encrypt(data, RSAEncryptionPadding.OaepSHA256)", "RSA", "MLKem")]
    [InlineData("rsa.TryEncrypt(data, data, RSAEncryptionPadding.OaepSHA256, out _)", "RSA", "MLKem")]
    [InlineData("rsa.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pss)", "RSA", "MLDsa")]
    [InlineData("rsa.TrySignData(data, data, HashAlgorithmName.SHA256, RSASignaturePadding.Pss, out _)", "RSA", "MLDsa")]
    [InlineData("rsa.SignHash(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pss)", "RSA", "MLDsa")]
    [InlineData("rsa.TrySignHash(data, data, HashAlgorithmName.SHA256, RSASignaturePadding.Pss, out _)", "RSA", "MLDsa")]
    [InlineData("ecdsa.SignData(data, HashAlgorithmName.SHA256)", "ECDsa", "MLDsa")]
    [InlineData("ecdsa.TrySignData(data, data, HashAlgorithmName.SHA256, out _)", "ECDsa", "MLDsa")]
    [InlineData("ecdsa.SignHash(data)", "ECDsa", "MLDsa")]
    [InlineData("ecdsa.TrySignHash(data, data, out _)", "ECDsa", "MLDsa")]
    [InlineData("ecdh.DeriveKeyMaterial(peer)", "ECDiffieHellman", "MLKem")]
    [InlineData("ecdh.DeriveKeyFromHash(peer, HashAlgorithmName.SHA256)", "ECDiffieHellman", "MLKem")]
    [InlineData("ecdh.DeriveKeyFromHmac(peer, HashAlgorithmName.SHA256, data)", "ECDiffieHellman", "MLKem")]
    [InlineData("ecdh.DeriveKeyTls(peer, data, data)", "ECDiffieHellman", "MLKem")]
    [InlineData("ecdh.DeriveRawSecretAgreement(peer)", "ECDiffieHellman", "MLKem")]
    public Task ActiveOperation_Reports_WhenEnabled(string operation, string algorithm, string replacement)
    {
        return AnalyzerTestRunner.VerifyAsync<PostQuantumMigrationAnalyzer>(
            $$"""
              using System.Security.Cryptography;
              class C
              {
                  void M(RSA rsa, ECDsa ecdsa, ECDiffieHellman ecdh, ECDiffieHellmanPublicKey peer, byte[] data)
                  {
                      _ = {|#0:{{operation}}|};
                  }
              }
              """,
            new DiagnosticResult("E128272", DiagnosticSeverity.Warning).WithLocation(0).WithArguments(algorithm, replacement),
            Enabled);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AliasAndOverride_Reports_WhenEnabled()
    {
        return AnalyzerTestRunner.VerifyAsync<PostQuantumMigrationAnalyzer>(
            """
            using System.Security.Cryptography;
            using RsaAlias = System.Security.Cryptography.RSA;
            abstract class CustomRsa : RsaAlias
            {
                public override byte[] Encrypt(byte[] data, RSAEncryptionPadding padding) => data;
            }
            class C
            {
                void M(CustomRsa rsa, byte[] data)
                {
                    _ = {|E128272:rsa.Encrypt(data, RSAEncryptionPadding.OaepSHA256)|};
                }
            }
            """,
            options: Enabled);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FrameworkProviderOverloads_Report_WhenEnabled()
    {
        return AnalyzerTestRunner.VerifyAsync<PostQuantumMigrationAnalyzer>(
            """
            using System.Security.Cryptography;
            class C
            {
                void M(RSACryptoServiceProvider rsa, byte[] data)
                {
                    _ = {|#0:rsa.Encrypt(data, true)|};
                    _ = {|#1:rsa.SignData(data, "SHA256")|};
                }
            }
            """,
            new DiagnosticResult("E128272", DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("RSACryptoServiceProvider", "MLKem"),
            new DiagnosticResult("E128272", DiagnosticSeverity.Warning)
                .WithLocation(1)
                .WithArguments("RSACryptoServiceProvider", "MLDsa"),
            Enabled);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task KemFactoryOnly_ReportsEncryptionOnly_WhenEnabled()
    {
        return AnalyzerTestRunner.VerifyAsync<PostQuantumMigrationAnalyzer>(
            """
            namespace System.Security.Cryptography
            {
                public sealed class MLKem
                {
                    public static MLKem GenerateKey() => new MLKem();
                }
            }
            class C
            {
                void M(System.Security.Cryptography.RSA rsa, byte[] data)
                {
                    _ = {|E128272:rsa.Encrypt(data, System.Security.Cryptography.RSAEncryptionPadding.OaepSHA256)|};
                    _ = rsa.SignData(data, System.Security.Cryptography.HashAlgorithmName.SHA256,
                        System.Security.Cryptography.RSASignaturePadding.Pss);
                }
            }
            """,
            options: Enabled with { References = ReferenceAssemblies.NetStandard.NetStandard20 });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task DsaFactoryOnly_ReportsSigningOnly_WhenEnabled()
    {
        return AnalyzerTestRunner.VerifyAsync<PostQuantumMigrationAnalyzer>(
            """
            namespace System.Security.Cryptography
            {
                public sealed class MLDsa
                {
                    public static MLDsa GenerateKey() => new MLDsa();
                }
            }
            class C
            {
                void M(System.Security.Cryptography.RSA rsa, byte[] data)
                {
                    _ = rsa.Encrypt(data, System.Security.Cryptography.RSAEncryptionPadding.OaepSHA256);
                    _ = {|E128272:rsa.SignData(data, System.Security.Cryptography.HashAlgorithmName.SHA256,
                        System.Security.Cryptography.RSASignaturePadding.Pss)|};
                }
            }
            """,
            options: Enabled with { References = ReferenceAssemblies.NetStandard.NetStandard20 });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task LegacyReadAndKeyManagement_NoReport_WhenEnabled()
    {
        return AnalyzerTestRunner.VerifyAsync<PostQuantumMigrationAnalyzer>(
            """
            using System.Security.Cryptography;
            class C
            {
                void M(RSA rsa, ECDsa ecdsa, byte[] data)
                {
                    _ = rsa.Decrypt(data, RSAEncryptionPadding.OaepSHA256);
                    _ = rsa.TryDecrypt(data, data, RSAEncryptionPadding.OaepSHA256, out _);
                    _ = rsa.VerifyData(data, data, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
                    _ = rsa.VerifyHash(data, data, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
                    _ = ecdsa.VerifyData(data, data, HashAlgorithmName.SHA256);
                    _ = ecdsa.VerifyHash(data, data);
                    _ = rsa.ExportParameters(false);
                    rsa.ImportParameters(default);
                    using var key = RSA.Create();
                    _ = MLKem.IsSupported;
                }
            }
            """,
            options: Enabled);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UnrelatedAndHiddenMethods_NoReport_WhenEnabled()
    {
        return AnalyzerTestRunner.VerifyAsync<PostQuantumMigrationAnalyzer>(
            """
            using System.Security.Cryptography;
            abstract class CustomRsa : RSA
            {
                public string Encrypt(string data) => data;
            }
            class ECDsa
            {
                public byte[] SignData(byte[] data) => data;
            }
            class C
            {
                void M(CustomRsa rsa, ECDsa ecdsa, byte[] data)
                {
                    _ = rsa.Encrypt("value");
                    _ = ecdsa.SignData(data);
                    using var aes = Aes.Create();
                    using var encryptor = aes.CreateEncryptor();
                    _ = SHA256.HashData(data);
                }
            }
            """,
            options: Enabled);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Descriptor_IsInformationalAndDisabled_ByDefault()
    {
        var descriptor = Assert.Single(new PostQuantumMigrationAnalyzer().SupportedDiagnostics);
        Assert.Equal(DiagnosticSeverity.Warning, descriptor.DefaultSeverity);
        Assert.False(descriptor.IsEnabledByDefault);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ActiveOperation_NoReport_WhenReplacementApiIsAbsent()
    {
        return AnalyzerTestRunner.VerifyAsync<PostQuantumMigrationAnalyzer>(
            """
            using System.Security.Cryptography;
            class C
            {
                byte[] M(RSA rsa, byte[] data) => rsa.Encrypt(data, RSAEncryptionPadding.OaepSHA256);
            }
            """,
            options: Enabled with { References = ReferenceAssemblies.NetStandard.NetStandard20 });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ActiveOperation_NoReport_WhenReplacementHasNoPublicFactory()
    {
        return AnalyzerTestRunner.VerifyAsync<PostQuantumMigrationAnalyzer>(
            """
            namespace System.Security.Cryptography
            {
                public sealed class MLKem
                {
                    private static MLKem GenerateKey() => new MLKem();
                }
                public sealed class MLDsa { }
            }
            class C
            {
                byte[] M(System.Security.Cryptography.RSA rsa, byte[] data) =>
                    rsa.SignData(data, System.Security.Cryptography.HashAlgorithmName.SHA256,
                        System.Security.Cryptography.RSASignaturePadding.Pss);
                byte[] N(System.Security.Cryptography.RSA rsa, byte[] data) =>
                    rsa.Encrypt(data, System.Security.Cryptography.RSAEncryptionPadding.OaepSHA256);
            }
            """,
            options: Enabled with { References = ReferenceAssemblies.NetStandard.NetStandard20 });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task GeneratedSource_NoReport_WhenEnabled()
    {
        return AnalyzerTestRunner.VerifyAsync<PostQuantumMigrationAnalyzer>(
            string.Empty,
            options: Enabled with
            {
                Sources =
                [
                    """
                    // <auto-generated/>
                    using System.Security.Cryptography;
                    class C
                    {
                        byte[] M(RSA rsa, byte[] data) => rsa.Encrypt(data, RSAEncryptionPadding.OaepSHA256);
                    }
                    """
                ]
            });
    }
}
