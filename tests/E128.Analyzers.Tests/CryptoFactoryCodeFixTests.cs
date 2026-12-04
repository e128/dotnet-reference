using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class CryptoFactoryCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<FipsDirectInstantiationAnalyzer, CryptoFactoryCodeFixProvider>(source, fixedCode);
    }

    private static Task VerifyNoFixAsync(string code)
    {
        return CodeFixTestRunner.NoFixAsync<FipsDirectInstantiationAnalyzer, CryptoFactoryCodeFixProvider>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReplacesTheParameterlessManagedCreation()
    {
        return VerifyFixAsync(
            """
            using System.Security.Cryptography;
            class C
            {
                void M()
                {
                    using var h = {|E128142:new SHA256Managed()|};
                }
            }
            """,
            """
            using System.Security.Cryptography;
            class C
            {
                void M()
                {
                    using var h = SHA256.Create();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReplacesTheRijndaelCreationWithTheAesFactory()
    {
        return VerifyFixAsync(
            """
            using System.Security.Cryptography;
            class C
            {
                void M()
                {
                    using var r = {|E128142:new RijndaelManaged()|};
                }
            }
            """,
            """
            using System.Security.Cryptography;
            class C
            {
                void M()
                {
                    using var r = Aes.Create();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_KeepsTheKeySizeArgument()
    {
        return VerifyFixAsync(
            """
            using System.Security.Cryptography;
            class C
            {
                void M()
                {
                    var rsa = {|E128142:new RSACng(3072)|};
                }
            }
            """,
            """
            using System.Security.Cryptography;
            class C
            {
                void M()
                {
                    var rsa = RSA.Create(3072);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_KeepsTheCurveArgument()
    {
        return VerifyFixAsync(
            """
            using System.Security.Cryptography;
            class C
            {
                void M()
                {
                    var ecdsa = {|E128142:new ECDsaCng(ECCurve.NamedCurves.nistP256)|};
                }
            }
            """,
            """
            using System.Security.Cryptography;
            class C
            {
                void M()
                {
                    var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_ForAConcretelyTypedDeclarator()
    {
        return VerifyNoFixAsync("""
                                using System.Security.Cryptography;
                                class C
                                {
                                    void M()
                                    {
                                        SHA256Managed h = {|E128142:new SHA256Managed()|};
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_ForTheRijndaelFactoryInvocation()
    {
        return VerifyNoFixAsync("""
                                using System.Security.Cryptography;
                                class C
                                {
                                    void M()
                                    {
                                        var r = {|E128142:Rijndael.Create()|};
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheCreationCarriesAnObjectInitializer()
    {
        return VerifyNoFixAsync("""
                                using System.Security.Cryptography;
                                class C
                                {
                                    void M()
                                    {
                                        var rsa = {|E128142:new RSACng { KeySize = 3072 }|};
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheCreationPassesThroughAConcreteParameter()
    {
        return VerifyNoFixAsync("""
                                using System.Security.Cryptography;
                                class C
                                {
                                    void M()
                                    {
                                        Use({|E128142:new SHA256Managed()|});
                                    }

                                    void Use(SHA256Managed value)
                                    {
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheCreationTargetsAField()
    {
        return VerifyNoFixAsync("""
                                using System.Security.Cryptography;
                                class C
                                {
                                    private readonly SHA256 hash = {|E128142:new SHA256Managed()|};
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheCreationTargetsAProperty()
    {
        return VerifyNoFixAsync("""
                                using System.Security.Cryptography;
                                class C
                                {
                                    private SHA256 Hash { get; } = {|E128142:new SHA256Managed()|};
                                }
                                """);
    }
}
