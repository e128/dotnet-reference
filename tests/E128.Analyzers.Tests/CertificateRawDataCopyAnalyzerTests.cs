using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class CertificateRawDataCopyAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenRawDataIsRead()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateRawDataCopyAnalyzer>("""
            using System.Security.Cryptography.X509Certificates;

            class C
            {
                int M(X509Certificate2 certificate)
                {
                    return {|E128372:certificate.RawData|}.Length;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenRawDataIsPassedToAMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateRawDataCopyAnalyzer>("""
            using System.Security.Cryptography;
            using System.Security.Cryptography.X509Certificates;

            class C
            {
                byte[] M(X509Certificate2 certificate)
                {
                    return SHA256.HashData({|E128372:certificate.RawData|});
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRawDataMemoryIsRead()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateRawDataCopyAnalyzer>("""
            using System.Security.Cryptography.X509Certificates;

            class C
            {
                int M(X509Certificate2 certificate)
                {
                    return certificate.RawDataMemory.Span.Length;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForARawDataPropertyOnAnotherType()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateRawDataCopyAnalyzer>("""
            class Other
            {
                public byte[] RawData => new byte[1];
            }

            class C
            {
                int M(Other other)
                {
                    return other.RawData.Length;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_InsideNameof()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateRawDataCopyAnalyzer>("""
            using System.Security.Cryptography.X509Certificates;

            class C
            {
                string M(X509Certificate2 certificate)
                {
                    return nameof(certificate.RawData);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCertificateHasNoRawDataMemory()
    {
        return AnalyzerTestRunner.VerifyAsync<CertificateRawDataCopyAnalyzer>(
            """
            using System.Security.Cryptography.X509Certificates;

            class C
            {
                int M(X509Certificate2 certificate)
                {
                    return certificate.RawData.Length;
                }
            }
            """,
            options: new AnalyzerTestOptions { References = ReferenceAssemblies.NetStandard.NetStandard20 });
    }
}
