using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class HttpClientInfiniteTimeoutAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task ObjectInitializer_WithInfiniteTimeSpan_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientInfiniteTimeoutAnalyzer>("""
                           using System.Net.Http;
                           using System.Threading;
                           class C
                           {
                               static HttpClient M()
                               {
                                   return new HttpClient { {|E128181:Timeout = Timeout.InfiniteTimeSpan|} };
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ObjectInitializer_WithFromMillisecondsNegativeOne_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientInfiniteTimeoutAnalyzer>("""
                           using System;
                           using System.Net.Http;
                           class C
                           {
                               static HttpClient M()
                               {
                                   return new HttpClient { {|E128181:Timeout = TimeSpan.FromMilliseconds(-1)|} };
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TargetTypedObjectInitializer_WithTimeSpanMaxValue_IsSilent()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientInfiniteTimeoutAnalyzer>("""
                           using System;
                           using System.Net.Http;
                           class C
                           {
                               static HttpClient M()
                               {
                                   HttpClient client = new() { Timeout = TimeSpan.MaxValue };
                                   return client;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PropertyAssignment_WithQualifiedInfiniteTimeSpan_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientInfiniteTimeoutAnalyzer>("""
                           using System.Net.Http;
                           class C
                           {
                               static void M(HttpClient client)
                               {
                                   {|E128181:client.Timeout = System.Threading.Timeout.InfiniteTimeSpan|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ConfigureHttpClientLambda_WithFromMillisecondsTimeoutInfinite_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientInfiniteTimeoutAnalyzer>("""
                           using System;
                           using System.Net.Http;
                           using System.Threading;
                           class C
                           {
                               static HttpClient Create()
                               {
                                   var client = new HttpClient();
                                   Configure(client, c => {|E128181:c.Timeout = TimeSpan.FromMilliseconds(Timeout.Infinite)|});
                                   return client;
                               }

                               static void Configure(HttpClient client, Action<HttpClient> configure)
                               {
                                   configure(client);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PropertyAssignment_WithFiniteTimeout_NoDiagnostic()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientInfiniteTimeoutAnalyzer>("""
                           using System;
                           using System.Net.Http;
                           class C
                           {
                               static void M(HttpClient client)
                               {
                                   client.Timeout = TimeSpan.FromSeconds(30);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PropertyAssignment_WithTimeoutBelowOneHundredMilliseconds_NoDiagnostic()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientInfiniteTimeoutAnalyzer>("""
                           using System;
                           using System.Net.Http;
                           class C
                           {
                               static void M(HttpClient client)
                               {
                                   client.Timeout = TimeSpan.FromMilliseconds(50);
                                   client.Timeout = TimeSpan.FromMilliseconds(-2);
                                   client.Timeout = TimeSpan.Zero;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PropertyAssignment_WithComputedTimeout_NoDiagnostic()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientInfiniteTimeoutAnalyzer>("""
                           using System;
                           using System.Net.Http;
                           class C
                           {
                               static void M(HttpClient client, TimeSpan timeout)
                               {
                                   client.Timeout = timeout;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FromMilliseconds_WithComputedArgument_NoDiagnostic()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientInfiniteTimeoutAnalyzer>("""
                           using System;
                           using System.Net.Http;
                           class C
                           {
                               static void M(HttpClient client, double milliseconds)
                               {
                                   client.Timeout = TimeSpan.FromMilliseconds(milliseconds);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task OtherTypeTimeoutProperty_NoDiagnostic()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientInfiniteTimeoutAnalyzer>("""
                           using System;
                           class Settings
                           {
                               public TimeSpan Timeout { get; set; }
                           }
                           class C
                           {
                               static void M(Settings settings)
                               {
                                   settings.Timeout = TimeSpan.MaxValue;
                               }
                           }
                           """);
    }

    private static Task VerifyAsync(string body)
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientInfiniteTimeoutAnalyzer>(
            "using System;\nusing System.Net.Http;\nusing System.Threading;\nclass Other { public TimeSpan Timeout { get; set; } }\n"
            + "class C\n{\n    TimeSpan _field;\n    void M(HttpClient client, Other other, int milliseconds)\n    {\n" + body + "\n    }\n}\n");
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("-1L")]
    [InlineData("-1.0")]
    [InlineData("-1")]
    public Task Reports_ForEveryConstantFormOfMinusOneMillisecond(string literal)
    {
        return VerifyAsync($$"""
                    {|E128181:client.Timeout = TimeSpan.FromMilliseconds({{literal}})|};
            """);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("TimeSpan.FromMilliseconds(-1.5)")]
    [InlineData("TimeSpan.FromMilliseconds(-2L)")]
    [InlineData("TimeSpan.FromMilliseconds(30000)")]
    [InlineData("TimeSpan.FromMilliseconds(milliseconds)")]
    [InlineData("TimeSpan.FromSeconds(-1)")]
    [InlineData("TimeSpan.Zero")]
    [InlineData("_field")]
    [InlineData("Timeout.InfiniteTimeSpan - TimeSpan.Zero")]
    public Task Silent_ForFiniteOrComputedTimeouts(string value)
    {
        return VerifyAsync($$"""
                    client.Timeout = {{value}};
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForATimeoutPropertyOnAnotherTypeAndForNonProperties()
    {
        return VerifyAsync("""
                    other.Timeout = Timeout.InfiniteTimeSpan;
                    _field = Timeout.InfiniteTimeSpan;
                    var local = TimeSpan.Zero;
                    local = Timeout.InfiniteTimeSpan;
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForAnotherHttpClientProperty()
    {
        return VerifyAsync("""
                    client.MaxResponseContentBufferSize = 10;
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForAnInfiniteTimeSpanNamedFieldOnAnotherType()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientInfiniteTimeoutAnalyzer>("""
            using System;
            using System.Net.Http;
            static class Limits { public static readonly TimeSpan InfiniteTimeSpan = TimeSpan.FromMilliseconds(-1); }
            class C
            {
                void M(HttpClient client)
                {
                    client.Timeout = Limits.InfiniteTimeSpan;
                }
            }
            """);
    }
}
