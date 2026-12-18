using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class UnregisteredServiceResolveAnalyzerTests
{

    private static AnalyzerTestOptions Options => new() { References = TestReferences.Net100WithDependencyInjectionAndHttp, MarkupOptions = MarkupOptions.UseFirstDescriptor };

    private static Task VerifyWithoutHttpAsync(string code, params DiagnosticResult[] expected)
    {
        return AnalyzerTestRunner.VerifyAsync<UnregisteredServiceResolveAnalyzer>(
            code,
            expected,
            new AnalyzerTestOptions { MarkupOptions = MarkupOptions.UseFirstDescriptor });
    }

    private static Task VerifyWithRegisteredServicesAsync(
        string registeredServices,
        string code,
        params DiagnosticResult[] expected)
    {
        return AnalyzerTestRunner.VerifyAsync<UnregisteredServiceResolveAnalyzer>(
            code,
            expected,
            new AnalyzerTestOptions
            {
                References = TestReferences.Net100WithDependencyInjectionAndHttp,
                MarkupOptions = MarkupOptions.UseFirstDescriptor,
                AnalyzerConfig = ("/.editorconfig", "is_global = true\ne128_registered_services = " + registeredServices)
            });
    }

    #region Fires

    [Fact]
    [Trait("Category", "CI")]
    public Task UnregisteredServiceResolveAnalyzer_ReportsResolve_WhenNoRegistrationExists()
    {
        return AnalyzerTestRunner.VerifyAsync<UnregisteredServiceResolveAnalyzer>("""
                           using System;
                           using Microsoft.Extensions.DependencyInjection;
                           interface IShape { }
                           class Square : IShape { }
                           class Startup
                           {
                               void Configure(IServiceCollection services)
                               {
                                   services.AddSingleton<Square>();
                               }
                           }
                           class Consumer
                           {
                               void Resolve(IServiceProvider provider)
                               {
                                   var shape = {|E128103:provider.GetRequiredService<IShape>()|};
                               }
                           }
                           """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UnregisteredServiceResolveAnalyzer_ReportsConstructorParameter_WhenRegisteredTypeDependsOnUnregisteredService()
    {
        return AnalyzerTestRunner.VerifyAsync<UnregisteredServiceResolveAnalyzer>("""
                           using Microsoft.Extensions.DependencyInjection;
                           interface IShape { }
                           class Consumer
                           {
                               public Consumer({|E128103:IShape shape|}) { }
                           }
                           class Startup
                           {
                               void Configure(IServiceCollection services)
                               {
                                   services.AddSingleton<Consumer>();
                               }
                           }
                           """, options: Options);
    }

    #endregion Fires

    #region Does Not Fire

    [Fact]
    [Trait("Category", "CI")]
    public Task UnregisteredServiceResolveAnalyzer_ReportsNothing_WhenGetServiceIsUsed()
    {
        return AnalyzerTestRunner.VerifyAsync<UnregisteredServiceResolveAnalyzer>("""
                           using System;
                           using Microsoft.Extensions.DependencyInjection;
                           interface IShape { }
                           class Consumer
                           {
                               void Resolve(IServiceProvider provider)
                               {
                                   var shape = provider.GetService<IShape>();
                               }
                           }
                           """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UnregisteredServiceResolveAnalyzer_ReportsNothing_WhenServiceIsFrameworkProvided()
    {
        return AnalyzerTestRunner.VerifyAsync<UnregisteredServiceResolveAnalyzer>("""
                           using System;
                           using System.Collections.Generic;
                           using Microsoft.Extensions.DependencyInjection;
                           interface ILogger<T> { }
                           interface IOptions<T> { }
                           interface IOptionsSnapshot<T> { }
                           interface IOptionsMonitor<T> { }
                           interface IHttpClientFactory { }
                           interface IConfiguration { }
                           interface IHostEnvironment { }
                           class Consumer
                           {
                               void Resolve(IServiceProvider provider)
                               {
                                   var logger = provider.GetRequiredService<ILogger<Consumer>>();
                                   var options = provider.GetRequiredService<IOptions<Consumer>>();
                                   var snapshot = provider.GetRequiredService<IOptionsSnapshot<Consumer>>();
                                   var monitor = provider.GetRequiredService<IOptionsMonitor<Consumer>>();
                                   var factory = provider.GetRequiredService<IHttpClientFactory>();
                                   var configuration = provider.GetRequiredService<IConfiguration>();
                                   var environment = provider.GetRequiredService<IHostEnvironment>();
                                   var services = provider.GetRequiredService<IServiceProvider>();
                                   var consumers = provider.GetRequiredService<IEnumerable<Consumer>>();
                               }
                           }
                           """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UnregisteredServiceResolveAnalyzer_ReportsNothing_WhenServiceIsRegisteredAsInterfaceImplementation()
    {
        return AnalyzerTestRunner.VerifyAsync<UnregisteredServiceResolveAnalyzer>("""
                           using System;
                           using Microsoft.Extensions.DependencyInjection;
                           interface IShape { }
                           class Square : IShape { }
                           class Startup
                           {
                               void Configure(IServiceCollection services)
                               {
                                   services.AddSingleton<IShape, Square>();
                               }
                           }
                           class Consumer
                           {
                               void Resolve(IServiceProvider provider)
                               {
                                   var shape = provider.GetRequiredService<IShape>();
                               }
                           }
                           """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UnregisteredServiceResolveAnalyzer_ReportsNothing_WhenServiceIsRegisteredAsOpenGeneric()
    {
        return AnalyzerTestRunner.VerifyAsync<UnregisteredServiceResolveAnalyzer>("""
                           using System;
                           using Microsoft.Extensions.DependencyInjection;
                           interface IRepository<T> { }
                           class Repository<T> : IRepository<T> { }
                           class Thing { }
                           class Startup
                           {
                               void Configure(IServiceCollection services)
                               {
                                   services.AddSingleton(typeof(IRepository<>), typeof(Repository<>));
                               }
                           }
                           class Consumer
                           {
                               void Resolve(IServiceProvider provider)
                               {
                                   var repository = provider.GetRequiredService<IRepository<Thing>>();
                               }
                           }
                           """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UnregisteredServiceResolveAnalyzer_ReportsNothing_WhenConstructorParameterIsOnUnregisteredType()
    {
        return AnalyzerTestRunner.VerifyAsync<UnregisteredServiceResolveAnalyzer>("""
                           using Microsoft.Extensions.DependencyInjection;
                           interface IShape { }
                           class Square : IShape { }
                           class Consumer
                           {
                               public Consumer(IShape shape) { }
                           }
                           class Startup
                           {
                               void Configure(IServiceCollection services)
                               {
                                   services.AddSingleton<Square>();
                               }
                           }
                           """, options: Options);
    }

    #endregion Does Not Fire

    #region Named HttpClient

    [Fact]
    [Trait("Category", "CI")]
    public Task UnregisteredServiceResolveAnalyzer_ReportsNamedClientResolve_WhenNoAddHttpClientRegistrationExists()
    {
        return AnalyzerTestRunner.VerifyAsync<UnregisteredServiceResolveAnalyzer>("""
                           using System.Net.Http;
                           class Consumer
                           {
                               void Resolve(IHttpClientFactory factory)
                               {
                                   var client = {|E128103:factory.CreateClient("api")|};
                               }
                           }
                           """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UnregisteredServiceResolveAnalyzer_ReportsNothing_WhenNamedClientIsRegistered()
    {
        return AnalyzerTestRunner.VerifyAsync<UnregisteredServiceResolveAnalyzer>("""
                           using System.Net.Http;
                           using Microsoft.Extensions.DependencyInjection;
                           class Startup
                           {
                               void Configure(IServiceCollection services)
                               {
                                   services.AddHttpClient("api");
                               }
                           }
                           class Consumer
                           {
                               void Resolve(IHttpClientFactory factory)
                               {
                                   var client = factory.CreateClient("api");
                               }
                           }
                           """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UnregisteredServiceResolveAnalyzer_ReportsNothing_WhenNamedClientIsRegisteredForATypedClient()
    {
        return AnalyzerTestRunner.VerifyAsync<UnregisteredServiceResolveAnalyzer>("""
                           using System.Net.Http;
                           using Microsoft.Extensions.DependencyInjection;
                           class ApiClient { }
                           class Startup
                           {
                               void Configure(IServiceCollection services)
                               {
                                   services.AddHttpClient<ApiClient>("api");
                               }
                           }
                           class Consumer
                           {
                               void Resolve(IHttpClientFactory factory)
                               {
                                   var client = factory.CreateClient("api");
                               }
                           }
                           """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UnregisteredServiceResolveAnalyzer_ReportsNothing_WhenClientNameIsEmpty()
    {
        return AnalyzerTestRunner.VerifyAsync<UnregisteredServiceResolveAnalyzer>("""
                           using System;
                           using System.Net.Http;
                           class Consumer
                           {
                               void Resolve(IHttpClientFactory factory)
                               {
                                   var fromEmptyConstant = factory.CreateClient(string.Empty);
                                   var fromEmptyLiteral = factory.CreateClient("");
                               }
                           }
                           """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UnregisteredServiceResolveAnalyzer_ReportsNothing_WhenClientIsUnnamed()
    {
        return AnalyzerTestRunner.VerifyAsync<UnregisteredServiceResolveAnalyzer>("""
                           using System.Net.Http;
                           class Consumer
                           {
                               void Resolve(IHttpClientFactory factory)
                               {
                                   var client = factory.CreateClient();
                               }
                           }
                           """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UnregisteredServiceResolveAnalyzer_ReportsNothing_WhenIHttpClientFactoryIsNotReferenced()
    {
        return VerifyWithoutHttpAsync("""
                                      using System.Net.Http;
                                      namespace Stubs
                                      {
                                          interface IHttpClientFactory
                                          {
                                              HttpClient CreateClient(string name);
                                          }
                                      }
                                      class Consumer
                                      {
                                          void Resolve(Stubs.IHttpClientFactory factory)
                                          {
                                              var client = factory.CreateClient("api");
                                          }
                                      }
                                      """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UnregisteredServiceResolveAnalyzer_ReportsNamedClientResolve_OncePerName()
    {
        return AnalyzerTestRunner.VerifyAsync<UnregisteredServiceResolveAnalyzer>("""
                           using System.Net.Http;
                           class Consumer
                           {
                               void Resolve(IHttpClientFactory factory)
                               {
                                   var first = {|E128103:factory.CreateClient("api")|};
                                   var second = factory.CreateClient("api");
                               }
                           }
                           """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UnregisteredServiceResolveAnalyzer_ReportsNamedClientResolve_WhenAddHttpClientIsDeclaredOnAnotherType()
    {
        return AnalyzerTestRunner.VerifyAsync<UnregisteredServiceResolveAnalyzer>("""
                           using System.Net.Http;
                           class Registrations
                           {
                               public void AddHttpClient(string name) { }
                           }
                           class Consumer
                           {
                               void Resolve(IHttpClientFactory factory, Registrations registrations)
                               {
                                   registrations.AddHttpClient("api");
                                   var client = {|E128103:factory.CreateClient("api")|};
                               }
                           }
                           """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UnregisteredServiceResolveAnalyzer_ReportsNothing_WhenNamedClientIsListedInTheOption()
    {
        return VerifyWithRegisteredServicesAsync(
            "HttpClient:api",
            """
            using System.Net.Http;
            class Consumer
            {
                void Resolve(IHttpClientFactory factory)
                {
                    var client = factory.CreateClient("api");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UnregisteredServiceResolveAnalyzer_ReportsNothing_WhenNamedClientOptionEntryIsMixedWithTypeEntries()
    {
        return VerifyWithRegisteredServicesAsync(
            "IShape, HttpClient:api, HttpClient:billing",
            """
            using System;
            using System.Net.Http;
            using Microsoft.Extensions.DependencyInjection;
            interface IShape { }
            class Consumer
            {
                void Resolve(IServiceProvider provider, IHttpClientFactory factory)
                {
                    var shape = provider.GetRequiredService<IShape>();
                    var api = factory.CreateClient("api");
                    var billing = factory.CreateClient("billing");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UnregisteredServiceResolveAnalyzer_ReportsResolve_WhenOnlyClientNameOptionEntryMatchesServiceName()
    {
        return VerifyWithRegisteredServicesAsync(
            "HttpClient:IShape",
            """
            using System;
            using Microsoft.Extensions.DependencyInjection;
            interface IShape { }
            class Consumer
            {
                void Resolve(IServiceProvider provider)
                {
                    var shape = {|E128103:provider.GetRequiredService<IShape>()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UnregisteredServiceResolveAnalyzer_ReportsNothing_WhenNamedClientOptionPrefixDiffersInCase()
    {
        return VerifyWithRegisteredServicesAsync(
            "httpclient:api",
            """
            using System.Net.Http;
            class Consumer
            {
                void Resolve(IHttpClientFactory factory)
                {
                    var client = factory.CreateClient("api");
                }
            }
            """);
    }

    #endregion Named HttpClient

    #region Acceptance Contract

    [Fact]
    [Trait("Category", "CI")]
    public Task UnregisteredServiceResolveAnalyzer_ReportsResolve_WhenRegisteredTypeSharesShortNameAcrossNamespaces()
    {
        return AnalyzerTestRunner.VerifyAsync<UnregisteredServiceResolveAnalyzer>("""
                           using System;
                           using Microsoft.Extensions.DependencyInjection;
                           namespace Alpha
                           {
                               class Shape { }
                           }
                           namespace Beta
                           {
                               class Shape { }
                           }
                           class Startup
                           {
                               void Configure(IServiceCollection services)
                               {
                                   services.AddSingleton<Alpha.Shape>();
                               }
                           }
                           class Consumer
                           {
                               void Resolve(IServiceProvider provider)
                               {
                                   var shape = {|E128103:provider.GetRequiredService<Beta.Shape>()|};
                               }
                           }
                           """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UnregisteredServiceResolveAnalyzer_ReportsResolve_WhenServiceIsUnregisteredAndAbsentFromOption()
    {
        return VerifyWithRegisteredServicesAsync(
            "IWidget",
            """
            using System;
            using Microsoft.Extensions.DependencyInjection;
            interface IShape { }
            class Consumer
            {
                void Resolve(IServiceProvider provider)
                {
                    var shape = {|E128103:provider.GetRequiredService<IShape>()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UnregisteredServiceResolveAnalyzer_ReportsNothing_WhenServiceIsListedInTheOption()
    {
        return VerifyWithRegisteredServicesAsync(
            "IShape",
            """
            using System;
            using Microsoft.Extensions.DependencyInjection;
            interface IShape { }
            class Consumer
            {
                void Resolve(IServiceProvider provider)
                {
                    var shape = provider.GetRequiredService<IShape>();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UnregisteredServiceResolveAnalyzer_ReportsNothing_WhenServiceIsFrameworkProvidedWithoutAGenericRegistration()
    {
        return AnalyzerTestRunner.VerifyAsync<UnregisteredServiceResolveAnalyzer>("""
                           using System;
                           using Microsoft.Extensions.DependencyInjection;
                           namespace Stubs
                           {
                               interface ILoggerFactory { }
                               interface HttpClient { }
                               interface HybridCache { }
                               interface IServer { }
                               interface TracerProvider { }
                               interface IChatCompletionService { }
                               interface ITextEmbeddingService { }
                               interface IImageEmbeddingService { }
                           }
                           class Consumer
                           {
                               void Resolve(IServiceProvider provider)
                               {
                                   var loggerFactory = provider.GetRequiredService<Stubs.ILoggerFactory>();
                                   var client = provider.GetRequiredService<Stubs.HttpClient>();
                                   var cache = provider.GetRequiredService<Stubs.HybridCache>();
                                   var server = provider.GetRequiredService<Stubs.IServer>();
                                   var tracer = provider.GetRequiredService<Stubs.TracerProvider>();
                                   var chat = provider.GetRequiredService<Stubs.IChatCompletionService>();
                                   var text = provider.GetRequiredService<Stubs.ITextEmbeddingService>();
                                   var image = provider.GetRequiredService<Stubs.IImageEmbeddingService>();
                               }
                           }
                           """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UnregisteredServiceResolveAnalyzer_ReportsNothing_WhenResolveSitsInsideRegistrationFactory()
    {
        return AnalyzerTestRunner.VerifyAsync<UnregisteredServiceResolveAnalyzer>("""
                           using System;
                           using Microsoft.Extensions.DependencyInjection;
                           interface IShape { }
                           interface IUnregistered { }
                           class Consumer
                           {
                               void Resolve(IServiceProvider provider)
                               {
                                   var shape = {|E128103:provider.GetRequiredService<IUnregistered>()|};
                               }
                           }
                           class Startup
                           {
                               void Configure(IServiceCollection services)
                               {
                                   services.AddSingleton<IShape>(sp =>
                                   {
                                       var unused = sp.GetRequiredService<IUnregistered>();
                                       return new Shape();
                                   });
                               }
                           }
                           class Shape : IShape { }
                           """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UnregisteredServiceResolveAnalyzer_ReportsNothing_WhenOptionEntriesCarryPadding()
    {
        return VerifyWithRegisteredServicesAsync(
            "  IShape ,  IWidget  ",
            """
            using System;
            using Microsoft.Extensions.DependencyInjection;
            interface IShape { }
            interface IWidget { }
            class Consumer
            {
                void Resolve(IServiceProvider provider)
                {
                    var shape = provider.GetRequiredService<IShape>();
                    var widget = provider.GetRequiredService<IWidget>();
                }
            }
            """);
    }

    #endregion Acceptance Contract
}
