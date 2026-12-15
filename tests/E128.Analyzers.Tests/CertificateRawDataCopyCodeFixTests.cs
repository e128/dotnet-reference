using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class CertificateRawDataCopyCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<CertificateRawDataCopyAnalyzer, CertificateRawDataCopyCodeFixProvider>(
            source,
            fixedCode,
            options: CodeFixTestRunner.StrictWarnings);
    }

    private static Task VerifyNoFixAsync(string source, params DiagnosticResult[] expected)
    {
        return CodeFixTestRunner.NoFixAsync<CertificateRawDataCopyAnalyzer, CertificateRawDataCopyCodeFixProvider>(
            source,
            expected: expected);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RawDataLength_FixedToRawDataMemorySpan()
    {
        return VerifyFixAsync(
            """
            using System.Security.Cryptography.X509Certificates;

            class C
            {
                int M(X509Certificate2 certificate)
                {
                    return {|E128372:certificate.RawData|}.Length;
                }
            }
            """,
            """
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
    public Task RawDataPassedToSpanOverload_FixedToRawDataMemorySpan()
    {
        return VerifyFixAsync(
            """
            using System.Security.Cryptography;
            using System.Security.Cryptography.X509Certificates;

            class C
            {
                byte[] M(X509Certificate2 certificate)
                {
                    return SHA256.HashData({|E128372:certificate.RawData|});
                }
            }
            """,
            """
            using System.Security.Cryptography;
            using System.Security.Cryptography.X509Certificates;

            class C
            {
                byte[] M(X509Certificate2 certificate)
                {
                    return SHA256.HashData(certificate.RawDataMemory.Span);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RawDataOnAChainedReceiver_FixedToRawDataMemorySpan()
    {
        return VerifyFixAsync(
            """
            using System.Security.Cryptography.X509Certificates;

            class C
            {
                X509Certificate2 Certificate => null!;

                byte M()
                {
                    return {|E128372:this.Certificate.RawData|}[0];
                }
            }
            """,
            """
            using System.Security.Cryptography.X509Certificates;

            class C
            {
                X509Certificate2 Certificate => null!;

                byte M()
                {
                    return this.Certificate.RawDataMemory.Span[0];
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RawDataAssignedToVarAndReturnedAsByteArray_NoFix()
    {
        return VerifyNoFixAsync(
            """
            using System.Security.Cryptography.X509Certificates;

            class C
            {
                byte[] M(X509Certificate2 certificate)
                {
                    var raw = {|E128372:certificate.RawData|};
                    return raw;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RawDataAssignedToByteArray_NoFix()
    {
        return VerifyNoFixAsync(
            """
            using System.Security.Cryptography.X509Certificates;

            class C
            {
                byte[] M(X509Certificate2 certificate)
                {
                    byte[] raw = {|E128372:certificate.RawData|};
                    return raw;
                }
            }
            """);
    }
}
