using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class GrpcCallCredentialsOverPlaintextAnalyzerTests
{
    private const string Stub = """
                                using System;
                                using Grpc.Core;
                                using Grpc.Net.Client;

                                namespace Grpc.Core
                                {
                                    public class ChannelCredentials { }
                                }

                                namespace Grpc.Net.Client
                                {
                                    public class GrpcChannelOptions
                                    {
                                        public Grpc.Core.ChannelCredentials? Credentials { get; set; }
                                    }

                                    public class GrpcChannel
                                    {
                                        public static GrpcChannel ForAddress(string address) => null!;
                                        public static GrpcChannel ForAddress(string address, GrpcChannelOptions options) => null!;
                                        public static GrpcChannel ForAddress(System.Uri address, GrpcChannelOptions options) => null!;
                                    }
                                }
                                """;

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<GrpcCallCredentialsOverPlaintextAnalyzer>(Stub + "\n" + code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenCredentialsUseAnHttpAddress()
    {
        return VerifyAsync("""



                           class C
                           {
                               void M()
                               {
                                   _ = {|E128295:GrpcChannel.ForAddress("http://example.com", new GrpcChannelOptions
                                   {
                                       Credentials = new ChannelCredentials()
                                   })|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenCredentialsUseAnHttpUri()
    {
        return VerifyAsync("""




                           class C
                           {
                               void M()
                               {
                                   _ = {|E128295:GrpcChannel.ForAddress(new Uri("http://example.com"), new GrpcChannelOptions
                                   {
                                       Credentials = new ChannelCredentials()
                                   })|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheAddressUsesHttps()
    {
        return VerifyAsync("""



                           class C
                           {
                               void M()
                               {
                                   _ = GrpcChannel.ForAddress("https://example.com", new GrpcChannelOptions
                                   {
                                       Credentials = new ChannelCredentials()
                                   });
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheAddressIsLoopback()
    {
        return VerifyAsync("""



                           class C
                           {
                               void M()
                               {
                                   _ = GrpcChannel.ForAddress("http://localhost:5000", new GrpcChannelOptions
                                   {
                                       Credentials = new ChannelCredentials()
                                   });
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenNoCredentialsAreConfigured()
    {
        return VerifyAsync("""


                           class C
                           {
                               void M()
                               {
                                   _ = GrpcChannel.ForAddress("http://example.com", new GrpcChannelOptions());
                               }
                           }
                           """);
    }
}
