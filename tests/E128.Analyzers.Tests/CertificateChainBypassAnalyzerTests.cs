using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class CertificateChainBypassAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheBuildResultIsDiscarded()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateChainBypassAnalyzer>("""
                           using System.Security.Cryptography.X509Certificates;

                           class C
                           {
                               void Run(X509Chain chain, X509Certificate2 certificate)
                               {
                                   [|chain.Build(certificate)|];
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBuildResultIsChecked()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateChainBypassAnalyzer>("""
                           using System.Security.Cryptography.X509Certificates;

                           class C
                           {
                               bool Run(X509Chain chain, X509Certificate2 certificate)
                               {
                                   return chain.Build(certificate);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThePolicyAllowsAnUnknownAuthority()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateChainBypassAnalyzer>("""
                           using System.Security.Cryptography.X509Certificates;

                           class C
                           {
                               void Run(X509ChainPolicy policy)
                               {
                                   [|policy.VerificationFlags = X509VerificationFlags.AllowUnknownCertificateAuthority|];
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThePolicyDisablesRevocation()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateChainBypassAnalyzer>("""
                           using System.Security.Cryptography.X509Certificates;

                           class C
                           {
                               void Run(X509ChainPolicy policy)
                               {
                                   [|policy.RevocationMode = X509RevocationMode.NoCheck|];
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenACompoundAssignmentAddsAnIgnoreFlag()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateChainBypassAnalyzer>("""
                           using System.Security.Cryptography.X509Certificates;

                           class C
                           {
                               void Run(X509Chain chain)
                               {
                                   [|chain.ChainPolicy.VerificationFlags |= X509VerificationFlags.AllowUnknownCertificateAuthority|];
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnObjectInitializerDisablesRevocation()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateChainBypassAnalyzer>("""
                           using System.Security.Cryptography.X509Certificates;

                           class C
                           {
                               X509ChainPolicy Run()
                               {
                                   return new X509ChainPolicy { [|RevocationMode = X509RevocationMode.NoCheck|] };
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnObjectInitializerIgnoresAFlag()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateChainBypassAnalyzer>("""
                           using System.Security.Cryptography.X509Certificates;

                           class C
                           {
                               X509ChainPolicy Run()
                               {
                                   return new X509ChainPolicy { [|VerificationFlags = X509VerificationFlags.IgnoreInvalidName|] };
                               }
                           }
                           """);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("IgnoreInvalidBasicConstraints")]
    [InlineData("IgnoreInvalidName")]
    [InlineData("IgnoreInvalidPolicy")]
    [InlineData("IgnoreEndRevocationUnknown")]
    [InlineData("IgnoreRootRevocationUnknown")]
    [InlineData("AllFlags")]
    public Task Reports_WhenThePolicyIgnoresAnyVerificationFlag(string flag)
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateChainBypassAnalyzer>($$"""
                           using System.Security.Cryptography.X509Certificates;

                           class C
                           {
                               void Run(X509ChainPolicy policy)
                               {
                                   [|policy.VerificationFlags = X509VerificationFlags.{{flag}}|];
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenThePolicyKeepsEveryCheck()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateChainBypassAnalyzer>("""
                           using System.Security.Cryptography.X509Certificates;

                           class C
                           {
                               void Run(X509ChainPolicy policy)
                               {
                                   policy.VerificationFlags = X509VerificationFlags.NoFlag;
                                   policy.RevocationMode = X509RevocationMode.Online;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheChainStatusIsReadAfterBuild()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateChainBypassAnalyzer>("""
                           using System.Security.Cryptography.X509Certificates;

                           class C
                           {
                               bool Run(X509Chain chain, X509Certificate2 certificate)
                               {
                                   chain.Build(certificate);
                                   return chain.ChainStatus.Length == 0;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheChainStatusIsOnlyLogged()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateChainBypassAnalyzer>("""
                           using System;
                           using System.Security.Cryptography.X509Certificates;

                           class C
                           {
                               bool Run(X509Chain chain, X509Certificate2 certificate)
                               {
                                   [|chain.Build(certificate)|];
                                   Console.WriteLine(chain.ChainStatus.Length);
                                   return true;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheChainStatusConditionOnlyLogs()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateChainBypassAnalyzer>("""
                           using System;
                           using System.Security.Cryptography.X509Certificates;

                           class C
                           {
                               bool Run(X509Chain chain, X509Certificate2 certificate)
                               {
                                   [|chain.Build(certificate)|];
                                   if (chain.ChainStatus.Length > 0)
                                   {
                                       Console.WriteLine("chain has errors");
                                   }

                                   return true;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheChainStatusGatesAFalseReturn()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateChainBypassAnalyzer>("""
                           using System.Security.Cryptography.X509Certificates;

                           class C
                           {
                               bool Run(X509Chain chain, X509Certificate2 certificate)
                               {
                                   chain.Build(certificate);
                                   if (chain.ChainStatus.Length > 0)
                                   {
                                       return false;
                                   }

                                   return true;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheChainStatusLoopGatesAThrow()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateChainBypassAnalyzer>("""
                           using System;
                           using System.Security.Cryptography.X509Certificates;

                           class C
                           {
                               void Run(X509Chain chain, X509Certificate2 certificate)
                               {
                                   chain.Build(certificate);
                                   foreach (var status in chain.ChainStatus)
                                   {
                                       if (status.Status != X509ChainStatusFlags.NoError)
                                       {
                                           throw new InvalidOperationException(status.StatusInformation);
                                       }
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnotherChainStatusIsRead()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateChainBypassAnalyzer>("""
                           using System.Security.Cryptography.X509Certificates;

                           class C
                           {
                               bool Run(X509Chain chain, X509Chain other, X509Certificate2 certificate)
                               {
                                   [|chain.Build(certificate)|];
                                   return other.ChainStatus.Length == 0;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheBuildResultIsAssignedToADiscard()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateChainBypassAnalyzer>("""
                           using System.Security.Cryptography.X509Certificates;

                           class C
                           {
                               void Run(X509Chain chain, X509Certificate2 certificate)
                               {
                                   _ = [|chain.Build(certificate)|];
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheBuildIsAConditionalCallWithADiscardedResult()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateChainBypassAnalyzer>("""
                           #nullable enable
                           using System.Security.Cryptography.X509Certificates;

                           class C
                           {
                               void Run(X509Chain? chain, X509Certificate2 certificate)
                               {
                                   chain?[|.Build(certificate)|];
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAWhileConditionChecksTheChainStatus()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateChainBypassAnalyzer>("""
                           using System.Security.Cryptography.X509Certificates;

                           class C
                           {
                               bool Run(X509Chain chain, X509Certificate2 certificate)
                               {
                                   chain.Build(certificate);
                                   while (chain.ChainStatus.Length > 0)
                                   {
                                       return false;
                                   }

                                   return true;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenOnlyALocalFunctionChecksTheChainStatus()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateChainBypassAnalyzer>("""
                           using System.Security.Cryptography.X509Certificates;

                           class C
                           {
                               void Run(X509Chain chain, X509Certificate2 certificate)
                               {
                                   {|E128266:chain.Build(certificate)|};
                                   bool HasNoErrors() => chain.ChainStatus.Length == 0;
                                   _ = HasNoErrors();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenChainPolicyValuesAreNotConstant()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateChainBypassAnalyzer>("""
                           using System.Security.Cryptography.X509Certificates;

                           class C
                           {
                               void Run(X509ChainPolicy policy, X509RevocationMode mode)
                               {
                                   policy.RevocationMode = mode;
                                   policy.UrlRetrievalTimeout = System.TimeSpan.FromSeconds(2);
                               }
                           }
                           """);
    }
}
