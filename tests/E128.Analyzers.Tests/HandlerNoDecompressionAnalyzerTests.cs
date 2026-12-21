using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class HandlerNoDecompressionAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task HttpClientHandler_NoDecompression_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<HandlerNoDecompressionAnalyzer>("""
            using System.Net.Http;
            class C
            {
                HttpClientHandler M()
                {
                    return {|E128214:new HttpClientHandler()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SocketsHttpHandler_NoDecompression_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<HandlerNoDecompressionAnalyzer>("""
            using System.Net.Http;
            class C
            {
                SocketsHttpHandler M()
                {
                    return {|E128214:new SocketsHttpHandler()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ImplicitCreation_NoDecompression_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<HandlerNoDecompressionAnalyzer>("""
            using System.Net.Http;
            class C
            {
                HttpClientHandler M()
                {
                    HttpClientHandler handler = {|E128214:new()|};
                    return handler;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ObjectInitializerWithDecompression_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<HandlerNoDecompressionAnalyzer>("""
            using System.Net;
            using System.Net.Http;
            class C
            {
                HttpClientHandler M()
                {
                    return new HttpClientHandler
                    {
                        AutomaticDecompression = DecompressionMethods.All
                    };
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AssignedAfterCreation_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<HandlerNoDecompressionAnalyzer>("""
            using System.Net;
            using System.Net.Http;
            class C
            {
                void M()
                {
                    var handler = new HttpClientHandler();
                    handler.AutomaticDecompression = DecompressionMethods.All;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task DerivedHandler_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<HandlerNoDecompressionAnalyzer>("""
            using System.Net;
            using System.Net.Http;
            class MyHandler : HttpClientHandler
            {
                public MyHandler()
                {
                    AutomaticDecompression = DecompressionMethods.All;
                }
            }

            class C
            {
                MyHandler M()
                {
                    return new MyHandler();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FieldInitializerConfiguredInConstructor_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<HandlerNoDecompressionAnalyzer>("""
            using System.Net;
            using System.Net.Http;
            class C
            {
                private readonly HttpClientHandler _handler = new HttpClientHandler();

                public C()
                {
                    _handler.AutomaticDecompression = DecompressionMethods.All;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FieldInitializerWithoutConfiguration_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<HandlerNoDecompressionAnalyzer>("""
            using System.Net.Http;
            class C
            {
                private readonly HttpClientHandler _handler = {|E128214:new HttpClientHandler()|};

                HttpClientHandler M() => _handler;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FieldAssignedInConstructor_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<HandlerNoDecompressionAnalyzer>("""
            using System.Net.Http;
            class C
            {
                private readonly HttpClientHandler _handler;

                public C()
                {
                    _handler = new HttpClientHandler();
                }

                HttpClientHandler M() => _handler;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnotherPartInADifferentFileMayConfigureTheField()
    {
        return AnalyzerTestRunner.VerifyAsync<HandlerNoDecompressionAnalyzer>(
            [
                """
                using System.Net.Http;
                partial class C
                {
                    private readonly HttpClientHandler _handler = new HttpClientHandler();
                }
                """,
                """
                using System.Net;
                partial class C
                {
                    public C()
                    {
                        _handler.AutomaticDecompression = DecompressionMethods.GZip;
                    }
                }
                """
            ]);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenALocalAssignedLaterGetsDecompression()
    {
        return AnalyzerTestRunner.VerifyAsync<HandlerNoDecompressionAnalyzer>("""
            using System.Net;
            using System.Net.Http;
            class C
            {
                void M()
                {
                    HttpClientHandler handler;
                    handler = new HttpClientHandler();
                    handler.AutomaticDecompression = DecompressionMethods.GZip;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fires_WhenLaterStatementsSetNothingOnTheHandler()
    {
        return AnalyzerTestRunner.VerifyAsync<HandlerNoDecompressionAnalyzer>("""
            using System.Net.Http;
            class C
            {
                void M(HttpClientHandler other, int[] numbers)
                {
                    var handler = {|E128214:new HttpClientHandler()|};
                    handler = other;
                    numbers[0] = 1;
                    handler.UseProxy = false;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fires_WhenDecompressionIsSetOnAnotherHandler()
    {
        return AnalyzerTestRunner.VerifyAsync<HandlerNoDecompressionAnalyzer>("""
            using System.Net;
            using System.Net.Http;
            class C
            {
                void M(HttpClientHandler other)
                {
                    var handler = {|E128214:new HttpClientHandler()|};
                    other.AutomaticDecompression = DecompressionMethods.GZip;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAFieldAssignmentReceivesTheHandler()
    {
        return AnalyzerTestRunner.VerifyAsync<HandlerNoDecompressionAnalyzer>("""
            using System.Net.Http;
            class C
            {
                private HttpClientHandler _handler;

                void M()
                {
                    _handler = new HttpClientHandler();
                }
            }
            """);
    }
}
