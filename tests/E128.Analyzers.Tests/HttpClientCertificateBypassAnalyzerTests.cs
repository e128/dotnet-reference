using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class HttpClientCertificateBypassAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task ClientWebSocketOptionsAcceptsEveryCertificate_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientCertificateBypassAnalyzer>("""
                                                                                   using System.Net.WebSockets;

                                                                                   class C
                                                                                   {
                                                                                       void M(ClientWebSocket socket)
                                                                                       {
                                                                                           {|E128156:socket.Options.RemoteCertificateValidationCallback = (_, _, _, _) => true|};
                                                                                       }
                                                                                   }
                                                                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ClientWebSocketOptionsInspectsErrors_StaysSilent()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientCertificateBypassAnalyzer>("""
                                                                                   using System.Net.Security;
                                                                                   using System.Net.WebSockets;

                                                                                   class C
                                                                                   {
                                                                                       void M(ClientWebSocket socket)
                                                                                       {
                                                                                           socket.Options.RemoteCertificateValidationCallback =
                                                                                               (_, _, _, errors) => errors is SslPolicyErrors.None;
                                                                                       }
                                                                                   }
                                                                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task WinHttpHandlerAcceptsEveryCertificate_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientCertificateBypassAnalyzer>("""
                                                                                   using System;
                                                                                   using System.Net.Http;

                                                                                   namespace System.Net.Http
                                                                                   {
                                                                                       public class WinHttpHandler
                                                                                       {
                                                                                           public Func<object, object, object, object, bool> ServerCertificateValidationCallback { get; set; } = null!;
                                                                                       }
                                                                                   }

                                                                                   class C
                                                                                   {
                                                                                       void M(WinHttpHandler handler)
                                                                                       {
                                                                                           {|E128156:handler.ServerCertificateValidationCallback = (_, _, _, _) => true|};
                                                                                       }
                                                                                   }
                                                                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task InitializerLambdaReturnsTrue_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientCertificateBypassAnalyzer>("""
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
                                                                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task BlockBodyReturnsTrue_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientCertificateBypassAnalyzer>("""
                                                                                   using System.Net.Http;
                                                                                   class C
                                                                                   {
                                                                                       HttpClient M()
                                                                                       {
                                                                                           var handler = new HttpClientHandler
                                                                                           {
                                                                                               {|E128156:ServerCertificateCustomValidationCallback = (_, _, _, _) => { return true; }|}
                                                                                           };

                                                                                           return new HttpClient(handler);
                                                                                       }
                                                                                   }
                                                                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task DangerousValidator_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientCertificateBypassAnalyzer>("""
                                                                                   using System.Net.Http;
                                                                                   class C
                                                                                   {
                                                                                       HttpClient M()
                                                                                       {
                                                                                           var handler = new HttpClientHandler
                                                                                           {
                                                                                               {|E128156:ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator|}
                                                                                           };

                                                                                           return new HttpClient(handler);
                                                                                       }
                                                                                   }
                                                                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CallbackChecksPolicyErrors_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientCertificateBypassAnalyzer>("""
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
    public Task ServicePointManagerCallback_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientCertificateBypassAnalyzer>("""
                                                                                   class C
                                                                                   {
                                                                                       void M()
                                                                                       {
                                                                                           System.Net.ServicePointManager.ServerCertificateValidationCallback = (_, _, _, _) => true;
                                                                                       }
                                                                                   }
                                                                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AnonymousMethodReturnsTrue_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientCertificateBypassAnalyzer>("""
                                                                                   using System.Net.Http;
                                                                                   class C
                                                                                   {
                                                                                       HttpClient M()
                                                                                       {
                                                                                           var handler = new HttpClientHandler
                                                                                           {
                                                                                               {|E128156:ServerCertificateCustomValidationCallback = delegate { return true; }|}
                                                                                           };

                                                                                           return new HttpClient(handler);
                                                                                       }
                                                                                   }
                                                                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ParenthesizedTrue_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientCertificateBypassAnalyzer>("""
                                                                                   using System.Net.Http;
                                                                                   class C
                                                                                   {
                                                                                       HttpClient M()
                                                                                       {
                                                                                           var handler = new HttpClientHandler
                                                                                           {
                                                                                               {|E128156:ServerCertificateCustomValidationCallback = (_, _, _, _) => (true)|}
                                                                                           };

                                                                                           return new HttpClient(handler);
                                                                                       }
                                                                                   }
                                                                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task MethodGroupReturningTrue_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientCertificateBypassAnalyzer>("""
                                                                                   using System.Net.Http;
                                                                                   class C
                                                                                   {
                                                                                       HttpClient M()
                                                                                       {
                                                                                           var handler = new HttpClientHandler
                                                                                           {
                                                                                               {|E128156:ServerCertificateCustomValidationCallback = Accept|}
                                                                                           };

                                                                                           return new HttpClient(handler);
                                                                                       }

                                                                                       private static bool Accept(
                                                                                           HttpRequestMessage request,
                                                                                           System.Security.Cryptography.X509Certificates.X509Certificate2 certificate,
                                                                                           System.Security.Cryptography.X509Certificates.X509Chain chain,
                                                                                           System.Net.Security.SslPolicyErrors errors) => true;
                                                                                   }
                                                                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SocketsHandlerSslOptionsAssignment_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientCertificateBypassAnalyzer>("""
                                                                                   using System.Net.Http;
                                                                                   class C
                                                                                   {
                                                                                       HttpClient M()
                                                                                       {
                                                                                           var handler = new SocketsHttpHandler();
                                                                                           {|E128156:handler.SslOptions.RemoteCertificateValidationCallback = (_, _, _, _) => true|};

                                                                                           return new HttpClient(handler);
                                                                                       }
                                                                                   }
                                                                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SslOptionsInitializer_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientCertificateBypassAnalyzer>("""
                                                                                   using System.Net.Security;
                                                                                   class C
                                                                                   {
                                                                                       SslClientAuthenticationOptions M()
                                                                                       {
                                                                                           return new SslClientAuthenticationOptions
                                                                                           {
                                                                                               {|E128156:RemoteCertificateValidationCallback = (_, _, _, _) => true|}
                                                                                           };
                                                                                       }
                                                                                   }
                                                                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SslOptionsCallbackChecksPolicyErrors_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientCertificateBypassAnalyzer>("""
                                                                                   using System.Net.Security;
                                                                                   class C
                                                                                   {
                                                                                       SslClientAuthenticationOptions M()
                                                                                       {
                                                                                           return new SslClientAuthenticationOptions
                                                                                           {
                                                                                               RemoteCertificateValidationCallback = (_, _, _, errors) => errors == SslPolicyErrors.None
                                                                                           };
                                                                                       }
                                                                                   }
                                                                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SslStreamCallbackReturnsTrue_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientCertificateBypassAnalyzer>("""
                                                                                   using System.IO;
                                                                                   using System.Net.Security;
                                                                                   class C
                                                                                   {
                                                                                       SslStream M(Stream inner)
                                                                                       {
                                                                                           return {|E128156:new SslStream(inner, false, (_, _, _, _) => true)|};
                                                                                       }
                                                                                   }
                                                                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SslStreamCallbackChecksPolicyErrors_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientCertificateBypassAnalyzer>("""
                                                                                   using System.IO;
                                                                                   using System.Net.Security;
                                                                                   class C
                                                                                   {
                                                                                       SslStream M(Stream inner)
                                                                                       {
                                                                                           return new SslStream(inner, false, (_, _, _, errors) => errors == SslPolicyErrors.None);
                                                                                       }
                                                                                   }
                                                                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task LambdaOrTrue_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientCertificateBypassAnalyzer>("""
                                                                                   using System.Net.Http;
                                                                                   class C
                                                                                   {
                                                                                       HttpClient M()
                                                                                       {
                                                                                           var handler = new HttpClientHandler
                                                                                           {
                                                                                               {|E128156:ServerCertificateCustomValidationCallback = (_, _, _, errors) => errors != 0 || true|}
                                                                                           };

                                                                                           return new HttpClient(handler);
                                                                                       }
                                                                                   }
                                                                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task BlockReturnsConstantTrue_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientCertificateBypassAnalyzer>("""
                                                                                   using System.Net.Http;
                                                                                   class C
                                                                                   {
                                                                                       const bool Accept = true;

                                                                                       HttpClient M()
                                                                                       {
                                                                                           var handler = new HttpClientHandler
                                                                                           {
                                                                                               {|E128156:ServerCertificateCustomValidationCallback = (_, _, _, _) => { return Accept; }|}
                                                                                           };

                                                                                           return new HttpClient(handler);
                                                                                       }
                                                                                   }
                                                                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task LocalChainReturningTrue_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientCertificateBypassAnalyzer>("""
                                                                                   using System;
                                                                                   using System.Net.Http;
                                                                                   using System.Net.Security;
                                                                                   using System.Security.Cryptography.X509Certificates;
                                                                                   class C
                                                                                   {
                                                                                       HttpClient M()
                                                                                       {
                                                                                           Func<HttpRequestMessage, X509Certificate2, X509Chain, SslPolicyErrors, bool> first = (_, _, _, _) => true;
                                                                                           var second = first;
                                                                                           var third = second;
                                                                                           var handler = new HttpClientHandler();
                                                                                           {|E128156:handler.ServerCertificateCustomValidationCallback = third|};
                                                                                           return new HttpClient(handler);
                                                                                       }
                                                                                   }
                                                                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task MultiStatementBlockReturningTrue_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientCertificateBypassAnalyzer>("""
                                                                                   using System.Net.Http;
                                                                                   class C
                                                                                   {
                                                                                       HttpClient M()
                                                                                       {
                                                                                           var handler = new HttpClientHandler();
                                                                                           {|E128156:handler.ServerCertificateCustomValidationCallback = (_, _, _, _) =>
                                                                                           {
                                                                                               _ = 1;
                                                                                               return true;
                                                                                           }|};
                                                                                           return new HttpClient(handler);
                                                                                       }
                                                                                   }
                                                                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task MultiStatementBlockWithAFalseReturn_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientCertificateBypassAnalyzer>("""
                                                                                   using System.Net.Http;
                                                                                   using System.Net.Security;
                                                                                   class C
                                                                                   {
                                                                                       HttpClient M()
                                                                                       {
                                                                                           var handler = new HttpClientHandler();
                                                                                           handler.ServerCertificateCustomValidationCallback = (_, _, _, errors) =>
                                                                                           {
                                                                                               if (errors != SslPolicyErrors.None)
                                                                                               {
                                                                                                   return false;
                                                                                               }

                                                                                               return true;
                                                                                           };
                                                                                           return new HttpClient(handler);
                                                                                       }
                                                                                   }
                                                                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCallbackMethodIsDeclaredInAnotherFile()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientCertificateBypassAnalyzer>(
            [
                """
                using System.Net.Http;
                partial class C
                {
                    HttpClient M()
                    {
                        var handler = new HttpClientHandler();
                        handler.ServerCertificateCustomValidationCallback = Accept;
                        return new HttpClient(handler);
                    }
                }
                """,
                """
                using System.Net.Http;
                using System.Net.Security;
                using System.Security.Cryptography.X509Certificates;
                partial class C
                {
                    static bool Accept(HttpRequestMessage m, X509Certificate2? c, X509Chain? ch, SslPolicyErrors e) => true;
                }
                """
            ]);
    }
}
