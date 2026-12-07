using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class HardcodedSecretPostQuantumTests
{
    private const string Stub = """
                                using System;
                                using System.Security.Cryptography;

                                namespace System.Security.Cryptography
                                {
                                    public abstract class MLKem
                                    {
                                        public static MLKem ImportPrivateKey(byte[] key) => null!;
                                        public static MLKem ImportPrivateKey(string key) => null!;
                                        public static MLKem GenerateKey() => null!;
                                    }

                                    public abstract class MLDsa
                                    {
                                        public static MLDsa ImportMLDsaPrivateKey(byte[] key) => null!;
                                        public static MLDsa ImportMLDsaPrivateKey(ReadOnlySpan<byte> key) => null!;
                                    }
                                }
                                """;

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<HardcodedSecretAnalyzer>(Stub + "\n" + code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenABase64KeyIsImported()
    {
        return VerifyAsync("""



                           class C
                           {
                               void M()
                               {
                                   _ = MLKem.ImportPrivateKey({|E128165:Convert.FromBase64String("AAECAwQFBgcICQoLDA0ODw==")|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenALiteralByteArrayIsImported()
    {
        return VerifyAsync("""


                           class C
                           {
                               void M()
                               {
                                   _ = MLKem.ImportPrivateKey({|E128165:new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 }|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAStaticReadonlyKeyIsImported()
    {
        return VerifyAsync("""


                           class C
                           {
                               static readonly byte[] Key = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 };

                               void M()
                               {
                                   _ = MLDsa.ImportMLDsaPrivateKey({|E128165:Key|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheKeyIsAParameter()
    {
        return VerifyAsync("""


                           class C
                           {
                               void M(byte[] key)
                               {
                                   _ = MLKem.ImportPrivateKey(key);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheKeyIsGenerated()
    {
        return VerifyAsync("""


                           class C
                           {
                               void M()
                               {
                                   _ = MLKem.ImportPrivateKey(MLKem.GenerateKey().ExportPrivateKey());
                               }
                           }

                           static class KeyExtensions
                           {
                               public static byte[] ExportPrivateKey(this MLKem key) => [];
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForANonPostQuantumImportMethod()
    {
        return VerifyAsync("""
                           class Loader
                           {
                               public static object ImportPrivateKey(byte[] key) => key;
                           }

                           class C
                           {
                               void M()
                               {
                                   _ = Loader.ImportPrivateKey(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 });
                               }
                           }
                           """);
    }
}
