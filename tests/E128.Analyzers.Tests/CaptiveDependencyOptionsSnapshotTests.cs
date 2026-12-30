using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class CaptiveDependencyOptionsSnapshotTests
{
    private const string Prelude = """
                                   using System;
                                   using System.Threading;
                                   using System.Threading.Tasks;
                                   using Microsoft.Extensions.DependencyInjection;
                                   using Microsoft.Extensions.DependencyInjection.Extensions;
                                   using Microsoft.Extensions.Hosting;
                                   using Microsoft.Extensions.Options;

                                   sealed class WorkerOptions
                                   {
                                       public int Interval { get; set; }
                                   }

                                   """;

    private static Task VerifyAsync(string code, ReferenceAssemblies? references = null)
    {
        return AnalyzerTestRunner.VerifyAsync<CaptiveDependencyAnalyzer>(
            Prelude + code,
            options: new AnalyzerTestOptions
            {
                References = references ?? TestReferences.Net100WithAspNetCore,
                MarkupOptions = MarkupOptions.UseFirstDescriptor
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task HostedService_TakesOptionsSnapshot_Fires()
    {
        return VerifyAsync("""
                           sealed class Worker : BackgroundService
                           {
                               public Worker(IOptionsSnapshot<WorkerOptions> options) { }
                               protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.CompletedTask;
                           }

                           static class Startup
                           {
                               static void Configure(IServiceCollection services)
                               {
                                   services.AddOptions();
                                   services.AddHostedService<{|E128154:Worker|}>();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Singleton_TakesOptionsSnapshot_Fires()
    {
        return VerifyAsync("""
                           sealed class Cache
                           {
                               public Cache(IOptionsSnapshot<WorkerOptions> options) { }
                           }

                           static class Startup
                           {
                               static void Configure(IServiceCollection services)
                               {
                                   services.Configure<WorkerOptions>(static options => options.Interval = 5);
                                   services.AddSingleton<{|E128154:Cache|}>();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task HostedService_TakesOptionsMonitor_IsSilent()
    {
        return VerifyAsync("""
                           sealed class Worker : BackgroundService
                           {
                               public Worker(IOptionsMonitor<WorkerOptions> monitor, IOptions<WorkerOptions> options) { }
                               protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.CompletedTask;
                           }

                           static class Startup
                           {
                               static void Configure(IServiceCollection services)
                               {
                                   services.AddOptions();
                                   services.AddHostedService<Worker>();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ScopedConsumer_TakesOptionsSnapshot_IsSilent()
    {
        return VerifyAsync("""
                           sealed class Handler
                           {
                               public Handler(IOptionsSnapshot<WorkerOptions> options) { }
                           }

                           static class Startup
                           {
                               static void Configure(IServiceCollection services)
                               {
                                   services.AddOptions();
                                   services.AddScoped<Handler>();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SnapshotRegistrationOverride_TypeOf_IsSilent()
    {
        return VerifyAsync("""
                           sealed class Worker : BackgroundService
                           {
                               public Worker(IOptionsSnapshot<WorkerOptions> options) { }
                               protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.CompletedTask;
                           }

                           static class Startup
                           {
                               static void Configure(IServiceCollection services)
                               {
                                   services.Replace(ServiceDescriptor.Singleton(typeof(IOptionsSnapshot<>), typeof(OptionsManager<>)));
                                   services.AddHostedService<Worker>();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SnapshotRegistrationOverride_GenericServiceType_IsSilent()
    {
        return VerifyAsync("""
                           sealed class Cache
                           {
                               public Cache(IOptionsSnapshot<WorkerOptions> options) { }
                           }

                           static class Startup
                           {
                               static void Configure(IServiceCollection services)
                               {
                                   services.AddSingleton<IOptionsSnapshot<WorkerOptions>, OptionsManager<WorkerOptions>>();
                                   services.AddSingleton<Cache>();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SnapshotResolvedFromScope_DoesNotCountAsOverride()
    {
        return VerifyAsync("""
                           sealed class Worker : BackgroundService
                           {
                               public Worker(IOptionsSnapshot<WorkerOptions> options) { }
                               protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.CompletedTask;
                           }

                           static class Startup
                           {
                               static void Configure(IServiceCollection services, IServiceProvider provider)
                               {
                                   services.AddHostedService<{|E128154:Worker|}>();
                                   using var scope = provider.CreateScope();
                                   _ = scope.ServiceProvider.GetRequiredService<IOptionsSnapshot<WorkerOptions>>();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SnapshotResolvedByTypeOf_DoesNotCountAsOverride()
    {
        return VerifyAsync("""
                           sealed class Worker : BackgroundService
                           {
                               public Worker(IOptionsSnapshot<WorkerOptions> options) { }
                               protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.CompletedTask;
                           }

                           static class Startup
                           {
                               static void Configure(IServiceCollection services, IServiceProvider provider)
                               {
                                   services.AddHostedService<{|E128154:Worker|}>();
                                   _ = provider.GetService(typeof(IOptionsSnapshot<WorkerOptions>));
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SeveralPublicConstructors_IsSilent()
    {
        return VerifyAsync("""
                           sealed class Worker : BackgroundService
                           {
                               public Worker(IOptionsSnapshot<WorkerOptions> options) { }
                               public Worker(IOptionsMonitor<WorkerOptions> monitor) { }
                               protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.CompletedTask;
                           }

                           static class Startup
                           {
                               static void Configure(IServiceCollection services)
                               {
                                   services.AddHostedService<Worker>();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoPublicConstructor_IsSilent()
    {
        return VerifyAsync("""
                           sealed class Cache
                           {
                               internal Cache(IOptionsSnapshot<WorkerOptions> options) { }
                           }

                           static class Startup
                           {
                               static void Configure(IServiceCollection services)
                               {
                                   services.AddSingleton<Cache>();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoOptionsReference_UserSnapshotType_IsSilent()
    {
        return AnalyzerTestRunner.VerifyAsync<CaptiveDependencyAnalyzer>(
            """
            using Microsoft.Extensions.DependencyInjection;

            namespace Microsoft.Extensions.Options.Lookalike
            {
                interface IOptionsSnapshot<T> { }
            }

            sealed class Cache
            {
                public Cache(Microsoft.Extensions.Options.Lookalike.IOptionsSnapshot<int> options) { }
            }

            static class Startup
            {
                static void Configure(IServiceCollection services)
                {
                    services.AddSingleton<Cache>();
                }
            }
            """,
            options: new AnalyzerTestOptions
            {
                References = TestReferences.Net100WithDependencyInjection,
                MarkupOptions = MarkupOptions.UseFirstDescriptor
            });
    }
}
