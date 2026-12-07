using System;
using E128.Reference.Core;
using E128.Reference.Core.Repositories;
using E128.Reference.Core.Services;
using E128.Reference.Web;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Architecture.Tests;

/// <summary>
///     Builds the production service registration with full validation.
/// </summary>
public sealed class DependencyInjectionTests
{
    [Fact]
    [Trait("Category", "CI")]
    public void Registrations_BuildWithValidation()
    {
        var services = new ServiceCollection();
        _ = services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        _ = services.AddLogging();
        _ = services.AddReferenceWebServices();

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });

        foreach (var descriptor in services)
        {
            if (!descriptor.ServiceType.IsGenericTypeDefinition)
            {
                _ = provider.GetService(descriptor.ServiceType);
            }
        }

        _ = provider.GetRequiredService<IOptions<GreetingOptions>>().Value;
        Assert.NotNull(provider.GetService<IGreetingService>());
        Assert.NotNull(provider.GetService<IGreetingRepository>());
    }

    [Fact]
    [Trait("Category", "CI")]
    public void ValidateOnBuild_RejectsAnUnconstructableType()
    {
        var services = new ServiceCollection();
        _ = services.AddSingleton<Delegate>();

        _ = Assert.Throws<ArgumentException>(() =>
        {
            using var provider = services.BuildServiceProvider(new ServiceProviderOptions
            {
                ValidateOnBuild = true,
                ValidateScopes = true
            });
        });
    }
}
