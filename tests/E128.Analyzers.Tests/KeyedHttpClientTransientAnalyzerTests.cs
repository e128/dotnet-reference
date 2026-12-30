using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class KeyedHttpClientTransientAnalyzerTests
{
    private static Task VerifyAsync(string code, ReferenceAssemblies? references = null)
    {
        return AnalyzerTestRunner.VerifyAsync<KeyedHttpClientTransientAnalyzer>(
            code,
            options: new AnalyzerTestOptions { References = references ?? TestReferences.Net100WithDependencyInjectionAndHttp });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NamedClient_TransientLifetime_Fires()
    {
        return VerifyAsync("""
                           using Microsoft.Extensions.DependencyInjection;
                           static class Startup
                           {
                               static void Configure(IServiceCollection services)
                               {
                                   services.AddHttpClient("github").AddAsKeyed({|E128471:ServiceLifetime.Transient|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task DefaultsBuilder_TransientLifetime_Fires()
    {
        return VerifyAsync("""
                           using Microsoft.Extensions.DependencyInjection;
                           static class Startup
                           {
                               static void Configure(IServiceCollection services)
                               {
                                   services.ConfigureHttpClientDefaults(static builder =>
                                       builder.AddAsKeyed({|E128471:ServiceLifetime.Transient|}));
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NamedArgument_ConstantLocal_Fires()
    {
        return VerifyAsync("""
                           using Microsoft.Extensions.DependencyInjection;
                           static class Startup
                           {
                               static void Configure(IServiceCollection services)
                               {
                                   const ServiceLifetime lifetime = ServiceLifetime.Transient;
                                   services.AddHttpClient("github").AddAsKeyed(lifetime: {|E128471:lifetime|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task DefaultLifetime_IsSilent()
    {
        return VerifyAsync("""
                           using Microsoft.Extensions.DependencyInjection;
                           static class Startup
                           {
                               static void Configure(IServiceCollection services)
                               {
                                   services.AddHttpClient("github").AddAsKeyed();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ScopedAndSingletonLifetimes_AreSilent()
    {
        return VerifyAsync("""
                           using Microsoft.Extensions.DependencyInjection;
                           static class Startup
                           {
                               static void Configure(IServiceCollection services)
                               {
                                   services.AddHttpClient("scoped").AddAsKeyed(ServiceLifetime.Scoped);
                                   services.AddHttpClient("singleton").AddAsKeyed(ServiceLifetime.Singleton);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NonConstantLifetime_IsSilent()
    {
        return VerifyAsync("""
                           using Microsoft.Extensions.DependencyInjection;
                           static class Startup
                           {
                               static void Configure(IServiceCollection services, ServiceLifetime lifetime)
                               {
                                   services.AddHttpClient("github").AddAsKeyed(lifetime);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UserDefinedAddAsKeyed_IsSilent()
    {
        return VerifyAsync("""
                           using Microsoft.Extensions.DependencyInjection;
                           sealed class Registry
                           {
                               public Registry AddAsKeyed(ServiceLifetime lifetime) => this;
                           }
                           static class Startup
                           {
                               static void Configure(IServiceCollection services, Registry registry)
                               {
                                   registry.AddAsKeyed(ServiceLifetime.Transient);
                                   services.AddHttpClient("github");
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoHttpFactoryReference_IsSilent()
    {
        return VerifyAsync(
            """
            using Microsoft.Extensions.DependencyInjection;
            sealed class Builder
            {
                public Builder AddAsKeyed(ServiceLifetime lifetime) => this;
            }
            static class Startup
            {
                static void Configure(Builder builder)
                {
                    builder.AddAsKeyed(ServiceLifetime.Transient);
                }
            }
            """,
            TestReferences.Net100WithDependencyInjection);
    }
}
