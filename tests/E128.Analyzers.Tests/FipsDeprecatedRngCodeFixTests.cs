using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class FipsDeprecatedRngCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<FipsDeprecatedRngAnalyzer, RngServiceProviderCodeFixProvider>(source, fixedCode);
    }

    private static Task VerifyNoFixAsync(string code)
    {
        return CodeFixTestRunner.NoFixAsync<FipsDeprecatedRngAnalyzer, RngServiceProviderCodeFixProvider>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReplacesTheParameterlessConstructor()
    {
        return VerifyFixAsync(
            """
            using System.Security.Cryptography;
            class C
            {
                void M()
                {
                    using var rng = {|E128147:new RNGCryptoServiceProvider()|};
                }
            }
            """,
            """
            using System.Security.Cryptography;
            class C
            {
                void M()
                {
                    using var rng = RandomNumberGenerator.Create();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheInstanceFlowsIntoAConcretelyTypedDeclaration()
    {
        return VerifyNoFixAsync("""
                                using System.Security.Cryptography;
                                class C
                                {
                                    void M()
                                    {
                                        using RNGCryptoServiceProvider rng = {|E128147:new RNGCryptoServiceProvider()|};
                                    }
                                }
                                """);
    }
}
