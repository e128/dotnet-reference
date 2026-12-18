using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class HttpClientTimeoutVsPipelineAnalyzerTests
{
    private const string ResilienceStub =
        """
        using Microsoft.Extensions.DependencyInjection;

        namespace Microsoft.Extensions.DependencyInjection
        {
            public interface IServiceCollection
            {
            }

            public interface IHttpClientBuilder
            {
                IHttpClientBuilder AddStandardResilienceHandler();

                IHttpClientBuilder AddStandardResilienceHandler(Action<HttpStandardResilienceOptions> configure);

                IHttpClientBuilder AddTimeout(TimeSpan timeout);
            }

            public sealed class HttpStandardResilienceOptions
            {
                public TimeoutOptions TotalRequestTimeout { get; set; } = new TimeoutOptions();
            }

            public sealed class TimeoutOptions
            {
                public TimeSpan Timeout { get; set; }
            }

            public static class ServiceCollectionExtensions
            {
                public static IHttpClientBuilder AddHttpClient(
                    this IServiceCollection services,
                    string name,
                    Action<HttpClient> configure)
                {
                    return new HttpClientBuilder();
                }
            }

            internal sealed class HttpClientBuilder : IHttpClientBuilder
            {
                public IHttpClientBuilder AddStandardResilienceHandler()
                {
                    return this;
                }

                public IHttpClientBuilder AddStandardResilienceHandler(Action<HttpStandardResilienceOptions> configure)
                {
                    return this;
                }

                public IHttpClientBuilder AddTimeout(TimeSpan timeout)
                {
                    return this;
                }
            }
        }
        """;

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientTimeoutVsPipelineAnalyzer>(
            "using System;\nusing System.Net.Http;\n\n" + ResilienceStub + "\n\n" + code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task HttpClientTimeoutVsPipelineAnalyzer_ReportsClientTimeoutEqualDefaultTotal_WhenStandardHandlerApplied()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(IServiceCollection services)
                               {
                                   services.AddHttpClient("api", client => {|E128413:client.Timeout = TimeSpan.FromSeconds(30)|})
                                       .AddStandardResilienceHandler();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task HttpClientTimeoutVsPipelineAnalyzer_ComparesInlineTotal_SkipsGreaterAndComputedTimeouts()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(IServiceCollection services, int seconds)
                               {
                                   services.AddHttpClient("below", client => {|E128413:client.Timeout = TimeSpan.FromSeconds(10)|})
                                       .AddStandardResilienceHandler(options => options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(45));

                                   services.AddHttpClient("equal", client => {|E128413:client.Timeout = TimeSpan.FromSeconds(45)|})
                                       .AddStandardResilienceHandler(options => options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(45));

                                   services.AddHttpClient("ticks", client => {|E128413:client.Timeout = TimeSpan.FromSeconds(30)|})
                                       .AddStandardResilienceHandler(options => options.TotalRequestTimeout.Timeout = TimeSpan.FromTicks(450_000_000));

                                   services.AddHttpClient("above", client => client.Timeout = TimeSpan.FromSeconds(50))
                                       .AddStandardResilienceHandler(options => options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(45));

                                   services.AddHttpClient("computed", client => client.Timeout = TimeSpan.FromSeconds(seconds))
                                       .AddStandardResilienceHandler();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task HttpClientTimeoutVsPipelineAnalyzer_SkipsMethodGroupAddTimeoutAndMissingHandler()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(IServiceCollection services)
                               {
                                   services.AddHttpClient("control", client => {|E128413:client.Timeout = TimeSpan.FromSeconds(10)|})
                                       .AddStandardResilienceHandler();

                                   services.AddHttpClient("method-group", client => client.Timeout = TimeSpan.FromSeconds(10))
                                       .AddStandardResilienceHandler(Configure);

                                   services.AddHttpClient("custom-timeout", client => client.Timeout = TimeSpan.FromSeconds(10))
                                       .AddStandardResilienceHandler()
                                       .AddTimeout(TimeSpan.FromSeconds(1));

                                   services.AddHttpClient("compound-total", client => client.Timeout = TimeSpan.FromSeconds(10))
                                       .AddStandardResilienceHandler(
                                           options => options.TotalRequestTimeout.Timeout += TimeSpan.FromSeconds(15));

                                   services.AddHttpClient("replaced-total", client => client.Timeout = TimeSpan.FromSeconds(10))
                                       .AddStandardResilienceHandler(
                                           options => options.TotalRequestTimeout = new TimeoutOptions
                                           {
                                               Timeout = TimeSpan.FromSeconds(45)
                                           });

                                   services.AddHttpClient("plain", client => client.Timeout = TimeSpan.FromSeconds(10));
                               }

                               void Configure(HttpStandardResilienceOptions options)
                               {
                                   options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(45);
                               }
                           }
                           """);
    }
}
