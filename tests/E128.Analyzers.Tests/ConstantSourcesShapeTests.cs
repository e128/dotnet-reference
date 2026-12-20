using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

/// <summary>
///     Drives the constant-source classifier through the static IV and nonce analyzer. A model
///     symmetric algorithm exposes an <see langword="object"/> IV property, so any expression shape can
///     reach the classifier without a type mismatch.
/// </summary>
public sealed class ConstantSourcesShapeTests
{
    private const string Preamble = """
                                    using System;
                                    using System.Security.Cryptography;
                                    using System.Text;

                                    sealed class FakeAlgorithm : SymmetricAlgorithm
                                    {
                                        public new object IV { get; set; } = new object();

                                        public override ICryptoTransform CreateDecryptor(byte[] rgbKey, byte[]? rgbIV) => throw new NotSupportedException();

                                        public override ICryptoTransform CreateEncryptor(byte[] rgbKey, byte[]? rgbIV) => throw new NotSupportedException();

                                        public override void GenerateIV() => throw new NotSupportedException();

                                        public override void GenerateKey() => throw new NotSupportedException();
                                    }


                                    """;

    private static Task VerifyAsync(string source)
    {
        return AnalyzerTestRunner.VerifyAsync<StaticIvOrNonceAnalyzer>(Preamble + source);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheIvIsAStringLiteral()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(FakeAlgorithm fake)
                               {
                                   fake.IV = {|E128296:"0123456789abcdef"|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheNonceIsAUtf8Literal()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(AesGcm aesGcm)
                               {
                                   var plaintext = new byte[4];
                                   var ciphertext = new byte[4];
                                   var tag = new byte[16];
                                   aesGcm.Encrypt({|E128296:"123456789012"u8|}, plaintext, ciphertext, tag);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheIvIsAnImplicitArrayOfLiterals()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(FakeAlgorithm fake)
                               {
                                   fake.IV = {|E128296:new[] { 1, 2, 3 }|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnImplicitArrayHoldsAVariable()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(FakeAlgorithm fake, int first)
                               {
                                   fake.IV = new[] { first, 2, 3 };
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheIvIsASizedArrayWithoutAnInitializer()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(FakeAlgorithm fake)
                               {
                                   fake.IV = {|E128296:new byte[16]|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnArrayInitializerHoldsAVariable()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(FakeAlgorithm fake, byte first)
                               {
                                   fake.IV = new byte[] { first, 2, 3 };
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheStaticFieldHoldsALiteral()
    {
        return VerifyAsync("""
                           class C
                           {
                               static readonly string SampleText = "fixture";

                               void M(FakeAlgorithm fake)
                               {
                                   fake.IV = {|E128296:SampleText|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheStaticFieldHoldsAnImplicitArray()
    {
        return VerifyAsync("""
                           class C
                           {
                               static readonly int[] Seed = new[] { 1, 2, 3 };

                               void M(FakeAlgorithm fake)
                               {
                                   fake.IV = {|E128296:Seed|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheStaticFieldIsComputed()
    {
        return VerifyAsync("""
                           class C
                           {
                               static readonly byte[] Seed = Make();

                               static byte[] Make() => new byte[16];

                               void M(FakeAlgorithm fake)
                               {
                                   fake.IV = Seed;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheStaticFieldHasNoInitializer()
    {
        return VerifyAsync("""
                           class C
                           {
                               static readonly byte[] Seed;

                               static C()
                               {
                                   Seed = new byte[16];
                               }

                               void M(FakeAlgorithm fake)
                               {
                                   fake.IV = Seed;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheStaticFieldComesFromMetadata()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(FakeAlgorithm fake)
                               {
                                   fake.IV = string.Empty;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenFromBase64StringBelongsToAnotherType()
    {
        return VerifyAsync("""
                           namespace Custom
                           {
                               static class Convert
                               {
                                   public static byte[] FromBase64String(string text) => new byte[16];
                               }
                           }

                           class C
                           {
                               void M(FakeAlgorithm fake)
                               {
                                   fake.IV = Custom.Convert.FromBase64String("AAECAwQFBgcICQoLDA0ODw==");
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenALiteralFeedsAnotherSingleArgumentMethod()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(FakeAlgorithm fake)
                               {
                                   fake.IV = Encoding.UTF8.GetBytes("0123456789abcdef");
                               }
                           }
                           """);
    }
}
