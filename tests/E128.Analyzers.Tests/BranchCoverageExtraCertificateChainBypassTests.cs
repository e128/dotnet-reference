using System;
using System.Threading.Tasks;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BranchCoverageExtraCertificateChainBypassTests
{
    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_NullContext_Throws()
    {
        var analyzer = new CertificateChainBypassAnalyzer();

        _ = Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenADerivedClassCallsBuildUnqualified()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateChainBypassAnalyzer>("""
                           using System.Security.Cryptography.X509Certificates;

                           class DerivedChain : X509Chain
                           {
                               void Run(X509Certificate2 certificate)
                               {
                                   [|Build(certificate)|];
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenBuildSitsInATopLevelStatement()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateChainBypassAnalyzer>("""
                           #nullable enable
                           using System.Security.Cryptography.X509Certificates;

                           X509Chain chain = new();
                           X509Certificate2 certificate = null!;
                           [|chain.Build(certificate)|];
                           """,
            options: new AnalyzerTestOptions { OutputKind = OutputKind.ConsoleApplication });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheChainStatusIsOnlyReadInAnIfBody()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateChainBypassAnalyzer>("""
                           using System.Security.Cryptography.X509Certificates;

                           class C
                           {
                               void Run(X509Chain chain, X509Certificate2 certificate, bool flag)
                               {
                                   [|chain.Build(certificate)|];
                                   if (flag)
                                   {
                                       _ = chain.ChainStatus;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheChainStatusIsOnlyReadInAWhileBody()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateChainBypassAnalyzer>("""
                           using System.Security.Cryptography.X509Certificates;

                           class C
                           {
                               void Run(X509Chain chain, X509Certificate2 certificate, bool flag)
                               {
                                   [|chain.Build(certificate)|];
                                   while (flag)
                                   {
                                       _ = chain.ChainStatus;
                                       flag = false;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheChainStatusIsOnlyReadInAForEachBody()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateChainBypassAnalyzer>("""
                           using System.Security.Cryptography.X509Certificates;

                           class C
                           {
                               void Run(X509Chain chain, X509Certificate2 certificate, string[] items)
                               {
                                   [|chain.Build(certificate)|];
                                   foreach (var item in items)
                                   {
                                       _ = chain.ChainStatus;
                                       _ = item;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRevocationModeUsesCompoundAssignment()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateChainBypassAnalyzer>("""
                           using System.Security.Cryptography.X509Certificates;

                           class C
                           {
                               void Run(X509ChainPolicy policy)
                               {
                                   policy.RevocationMode |= X509RevocationMode.NoCheck;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenVerificationFlagsAreNotConstant()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateChainBypassAnalyzer>("""
                           using System.Security.Cryptography.X509Certificates;

                           class C
                           {
                               void Run(X509ChainPolicy policy, X509VerificationFlags flags)
                               {
                                   policy.VerificationFlags = flags;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenVerificationFlagsHoldAnUnknownValue()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateChainBypassAnalyzer>("""
                           using System.Security.Cryptography.X509Certificates;

                           class C
                           {
                               void Run(X509ChainPolicy policy)
                               {
                                   [|policy.VerificationFlags = (X509VerificationFlags)1073741824|];
                               }
                           }
                           """);
    }
}
