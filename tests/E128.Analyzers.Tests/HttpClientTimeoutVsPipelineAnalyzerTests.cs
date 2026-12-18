using System;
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

                IHttpClientBuilder AddStandardResilienceHandler(
                    Action<HttpStandardResilienceOptions> first,
                    Action<HttpStandardResilienceOptions> second);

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

                public IHttpClientBuilder AddStandardResilienceHandler(
                    Action<HttpStandardResilienceOptions> first,
                    Action<HttpStandardResilienceOptions> second)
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

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_RejectsNullContext()
    {
        _ = Assert.Throws<ArgumentNullException>(static () => new HttpClientTimeoutVsPipelineAnalyzer().Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task HttpClientTimeoutVsPipelineAnalyzer_SkipsAssignmentsOutsideAHandlerChain()
    {
        return VerifyAsync("""
                           class C
                           {
                               void Direct(HttpClient client)
                               {
                                   client.Timeout = TimeSpan.FromSeconds(10);
                               }

                               void LocalLambda(HttpClient client)
                               {
                                   Action<HttpClient> configure = other => other.Timeout = TimeSpan.FromSeconds(10);
                                   configure(client);
                               }

                               void Constructed()
                               {
                                   _ = new Action<HttpClient>(client => client.Timeout = TimeSpan.FromSeconds(10));
                               }

                               void Configure(string name, Action<HttpClient> configure)
                               {
                               }

                               void OtherCall()
                               {
                                   Configure("x", client => client.Timeout = TimeSpan.FromSeconds(10));
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task HttpClientTimeoutVsPipelineAnalyzer_HandlesHandlerAndConfigureShapes()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(IServiceCollection services)
                               {
                                   services.AddHttpClient("two-handlers", client => {|E128413:client.Timeout = TimeSpan.FromSeconds(10)|})
                                       .AddStandardResilienceHandler()
                                       .AddStandardResilienceHandler();

                                   services.AddHttpClient("two-args", client => client.Timeout = TimeSpan.FromSeconds(10))
                                       .AddStandardResilienceHandler(options => { }, options => { });

                                   services.AddHttpClient("empty-configure", client => {|E128413:client.Timeout = TimeSpan.FromSeconds(10)|})
                                       .AddStandardResilienceHandler(options => { });

                                   services.AddHttpClient("block-configure", client => {|E128413:client.Timeout = TimeSpan.FromSeconds(10)|})
                                       .AddStandardResilienceHandler(options =>
                                       {
                                           options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(45);
                                       });

                                   services.AddHttpClient("nested-configure", client => {|E128413:client.Timeout = TimeSpan.FromSeconds(10)|})
                                       .AddStandardResilienceHandler(options =>
                                       {
                                           Action nested = () => options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(45);
                                       });
                               }
                           }
                           """);
    }

    private const string NonTimeSpanSources =
        """
        class C
        {
            static class Helper
            {
                public static TimeSpan From() => TimeSpan.Zero;

                public static TimeSpan FromSeconds(double value) => TimeSpan.FromSeconds(value);
            }

            void M(IServiceCollection services)
            {
                services.AddHttpClient("non-invocation", client => client.Timeout = TimeSpan.Zero)
                    .AddStandardResilienceHandler();

                services.AddHttpClient("identifier-invocation", client => client.Timeout = GetTimeout())
                    .AddStandardResilienceHandler();

                services.AddHttpClient("zero-arg-helper", client => client.Timeout = Helper.From())
                    .AddStandardResilienceHandler();

                services.AddHttpClient("non-timespan-type", client => client.Timeout = Helper.FromSeconds(10))
                    .AddStandardResilienceHandler();

                services.AddHttpClient("ticks-long", client => {|E128413:client.Timeout = TimeSpan.FromTicks(150_000_000L)|})
                    .AddStandardResilienceHandler();

                services.AddHttpClient("ticks-short", client => client.Timeout = TimeSpan.FromTicks((short)1))
                    .AddStandardResilienceHandler();

                services.AddHttpClient("long", client => {|E128413:client.Timeout = TimeSpan.FromSeconds(1L)|})
                    .AddStandardResilienceHandler();

                services.AddHttpClient("double", client => {|E128413:client.Timeout = TimeSpan.FromSeconds(1d)|})
                    .AddStandardResilienceHandler();

                services.AddHttpClient("float", client => {|E128413:client.Timeout = TimeSpan.FromSeconds(1f)|})
                    .AddStandardResilienceHandler();

                services.AddHttpClient("short", client => {|E128413:client.Timeout = TimeSpan.FromSeconds((short)1)|})
                    .AddStandardResilienceHandler();

                services.AddHttpClient("ushort", client => {|E128413:client.Timeout = TimeSpan.FromSeconds((ushort)1)|})
                    .AddStandardResilienceHandler();

                services.AddHttpClient("uint", client => {|E128413:client.Timeout = TimeSpan.FromSeconds(1u)|})
                    .AddStandardResilienceHandler();

                services.AddHttpClient("ulong", client => {|E128413:client.Timeout = TimeSpan.FromSeconds(1ul)|})
                    .AddStandardResilienceHandler();

                services.AddHttpClient("byte", client => {|E128413:client.Timeout = TimeSpan.FromSeconds((byte)1)|})
                    .AddStandardResilienceHandler();

                services.AddHttpClient("sbyte", client => {|E128413:client.Timeout = TimeSpan.FromSeconds((sbyte)1)|})
                    .AddStandardResilienceHandler();

                services.AddHttpClient("char", client => client.Timeout = TimeSpan.FromSeconds('a'))
                    .AddStandardResilienceHandler();

                services.AddHttpClient("nan", client => client.Timeout = TimeSpan.FromSeconds(double.NaN))
                    .AddStandardResilienceHandler();

                services.AddHttpClient("infinity", client => client.Timeout = TimeSpan.FromSeconds(double.PositiveInfinity))
                    .AddStandardResilienceHandler();

                services.AddHttpClient("overflow", client => client.Timeout = TimeSpan.FromDays(1e300))
                    .AddStandardResilienceHandler();
            }

            TimeSpan GetTimeout() => TimeSpan.FromSeconds(10);
        }
        """;

    [Fact]
    [Trait("Category", "CI")]
    public Task HttpClientTimeoutVsPipelineAnalyzer_SkipsNonTimeSpanSources_AndReadsEveryNumericConstant()
    {
        return VerifyAsync(NonTimeSpanSources);
    }
}
