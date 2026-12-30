using System;
using E128.Reference.Core;
using E128.Reference.Core.Repositories;
using E128.Reference.Core.Services;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace E128.Reference.Web;

/// <summary>
///     The production service registrations, shared by the web app and the DI architecture test.
/// </summary>
internal static class ReferenceWebRegistration
{
    internal static IServiceCollection AddReferenceWebServices(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        _ = services.AddGreetingOptions();
        _ = services.AddOptions<KestrelServerOptions>()
            .Configure<IOptions<GreetingOptions>>(static (server, limits) =>
                server.Limits.MaxRequestBodySize = limits.Value.MaxRequestBodyLength);
        _ = services.AddSingleton<Greeter>();
        _ = services.AddSingleton(TimeProvider.System);
        _ = services.AddSingleton<IGreetingRepository>(static provider =>
            new InMemoryGreetingRepository(
                provider.GetRequiredService<IOptions<GreetingOptions>>().Value));
        _ = services.AddSingleton<IGreetingService>(static provider =>
            new GreetingService(
                provider.GetRequiredService<Greeter>(),
                provider.GetRequiredService<IGreetingRepository>(),
                provider.GetRequiredService<TimeProvider>(),
                provider.GetRequiredService<IOptions<GreetingOptions>>().Value));
        _ = services.AddKeyedSingleton(nameof(IUnexpectedErrorSink),
            static (_, _) => LoggerFactory.Create(static logging => logging.AddConsole()));
        _ = services.AddSingleton<IUnexpectedErrorSink, LoggerErrorSink>();
        _ = services.AddExceptionHandler<UnexpectedExceptionHandler>();
        _ = services.AddHealthChecks();
        _ = services.ConfigureHttpJsonOptions(static options =>
            options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppJsonContext.Default));
        return services;
    }
}
