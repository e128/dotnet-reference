using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ChainVerificationFlagsCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<CertificateChainBypassAnalyzer, ChainVerificationFlagsCodeFixProvider>(
            source,
            fixedCode,
            options: CodeFixTestRunner.StrictWarnings);
    }

    private static Task VerifyNoFixAsync(string code)
    {
        return CodeFixTestRunner.NoFixAsync<CertificateChainBypassAnalyzer, ChainVerificationFlagsCodeFixProvider>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheCompoundAssignmentIsTheWholeBracelessIfBody()
    {
        return VerifyNoFixAsync(
            """
            using System.Security.Cryptography.X509Certificates;
            class C
            {
                void M(bool weaken)
                {
                    var policy = new X509ChainPolicy();
                    if (weaken)
                        {|E128266:policy.VerificationFlags |= X509VerificationFlags.AllowUnknownCertificateAuthority|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_RestoresNoFlagOnTheAssignment()
    {
        return VerifyFixAsync(
            """
            using System.Security.Cryptography.X509Certificates;
            class C
            {
                void M()
                {
                    var policy = new X509ChainPolicy();
                    {|E128266:policy.VerificationFlags = X509VerificationFlags.AllowUnknownCertificateAuthority|};
                }
            }
            """,
            """
            using System.Security.Cryptography.X509Certificates;
            class C
            {
                void M()
                {
                    var policy = new X509ChainPolicy();
                    policy.VerificationFlags = X509VerificationFlags.NoFlag;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_RemovesTheCompoundOrAssignment()
    {
        return VerifyFixAsync(
            """
            using System.Security.Cryptography.X509Certificates;
            class C
            {
                void M()
                {
                    var policy = new X509ChainPolicy();
                    {|E128266:policy.VerificationFlags |= X509VerificationFlags.AllowUnknownCertificateAuthority|};
                }
            }
            """,
            """
            using System.Security.Cryptography.X509Certificates;
            class C
            {
                void M()
                {
                    var policy = new X509ChainPolicy();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_ForTheRevocationModeNoCheckShape()
    {
        return VerifyNoFixAsync("""
                                using System.Security.Cryptography.X509Certificates;
                                class C
                                {
                                    void M()
                                    {
                                        var policy = new X509ChainPolicy();
                                        {|E128266:policy.RevocationMode = X509RevocationMode.NoCheck|};
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_ForTheDiscardedBuildResult()
    {
        return VerifyNoFixAsync("""
                                using System.Security.Cryptography.X509Certificates;
                                class C
                                {
                                    void M(X509Chain chain, X509Certificate2 certificate)
                                    {
                                        {|E128266:chain.Build(certificate)|};
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheCompoundAssignmentSitsInsideAConditionalDirective()
    {
        return VerifyNoFixAsync("""
                                using System.Security.Cryptography.X509Certificates;
                                class C
                                {
                                    void M()
                                    {
                                        var policy = new X509ChainPolicy();
                                #if true
                                        {|E128266:policy.VerificationFlags |= X509VerificationFlags.AllowUnknownCertificateAuthority|};
                                #endif
                                    }
                                }
                                """);
    }
}
