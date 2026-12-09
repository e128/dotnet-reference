using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class HttpClientCertificateBypassCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<HttpClientCertificateBypassAnalyzer, CertificateValidationBypassCodeFixProvider>(
            source,
            fixedCode,
            options: CodeFixTestRunner.StrictWarnings);
    }

    private static Task VerifyNoFixAsync(string code)
    {
        return CodeFixTestRunner.NoFixAsync<HttpClientCertificateBypassAnalyzer, CertificateValidationBypassCodeFixProvider>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheAssignmentIsTheWholeBracelessIfBody()
    {
        return VerifyNoFixAsync(
            """
            using System.Net.Http;
            class C
            {
                HttpClient M(bool weak)
                {
                    var handler = new HttpClientHandler();
                    if (weak)
                        {|E128156:handler.ServerCertificateCustomValidationCallback = (_, _, _, _) => true|};
                    return new HttpClient(handler);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_RemovesTheInitializerAssignment()
    {
        return VerifyFixAsync(
            """
            using System.Net.Http;
            class C
            {
                HttpClient M()
                {
                    var handler = new HttpClientHandler
                    {
                        {|E128156:ServerCertificateCustomValidationCallback = (_, _, _, _) => true|}
                    };

                    return new HttpClient(handler);
                }
            }
            """,
            """
            using System.Net.Http;
            class C
            {
                HttpClient M()
                {
                    var handler = new HttpClientHandler();

                    return new HttpClient(handler);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_RemovesTheAssignmentStatement()
    {
        return VerifyFixAsync(
            """
            using System.Net.Http;
            class C
            {
                HttpClient M()
                {
                    var handler = new HttpClientHandler();
                    {|E128156:handler.ServerCertificateCustomValidationCallback = (_, _, _, _) => true|};
                    return new HttpClient(handler);
                }
            }
            """,
            """
            using System.Net.Http;
            class C
            {
                HttpClient M()
                {
                    var handler = new HttpClientHandler();
                    return new HttpClient(handler);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_DropsTheSslStreamArgument()
    {
        return VerifyFixAsync(
            """
            using System.IO;
            using System.Net.Security;
            class C
            {
                SslStream M(Stream inner)
                {
                    return {|E128156:new SslStream(inner, false, (_, _, _, _) => true)|};
                }
            }
            """,
            """
            using System.IO;
            using System.Net.Security;
            class C
            {
                SslStream M(Stream inner)
                {
                    return new SslStream(inner, false);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheCallbackChecksPolicyErrors()
    {
        return VerifyNoFixAsync("""
                                using System.Net.Http;
                                class C
                                {
                                    HttpClient M()
                                    {
                                        var handler = new HttpClientHandler
                                        {
                                            ServerCertificateCustomValidationCallback = (_, _, _, errors) => errors == System.Net.Security.SslPolicyErrors.None
                                        };

                                        return new HttpClient(handler);
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheAssignmentStatementSitsInsideAConditionalDirective()
    {
        return VerifyNoFixAsync("""
                                using System.Net.Http;
                                class C
                                {
                                    HttpClient M()
                                    {
                                        var handler = new HttpClientHandler();
                                #if true
                                        {|E128156:handler.ServerCertificateCustomValidationCallback = (_, _, _, _) => true|};
                                #endif
                                        return new HttpClient(handler);
                                    }
                                }
                                """);
    }
}
