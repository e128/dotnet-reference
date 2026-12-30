using E128.Reference.Core;
using Microsoft.Extensions.DependencyInjection;

namespace E128.Reference.Web;

internal static class GreetingOptionsRegistration
{
    internal static IServiceCollection AddGreetingOptions(this IServiceCollection services)
    {
        _ = services.AddOptions<GreetingOptions>()
            .BindConfiguration(GreetingOptions.SectionName)
            .Validate(static options => options.HasValidMaxNameLength(), "The maximum name length must be positive.")
            .Validate(static options => options.HasValidMaxRetainedGreetings(), "The retained greeting capacity must be positive.")
            .Validate(static options => options.HasValidMaxRecentCount(), "The maximum query count must be positive.")
            .Validate(static options => options.HasValidDefaultRecentCount(),
                "The default query count must be positive and at most the maximum query count.")
            .Validate(static options => options.HasValidMaxRequestBodyLength(), "The request body size limit must be positive.")
            .ValidateOnStart();

        return services;
    }
}
