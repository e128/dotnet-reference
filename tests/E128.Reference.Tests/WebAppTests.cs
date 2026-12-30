using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Threading.Tasks;
using E128.Reference.Core;
using E128.Reference.Core.Models;
using E128.Reference.Web;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace E128.Reference.Tests;

public sealed class WebAppTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>, IDisposable
{
    private readonly HttpClient _client = factory.CreateClient();

    public void Dispose()
    {
        _client.Dispose();
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Root_ReturnsOk_WithGreeting()
    {
        using var response = await _client.GetAsync(new Uri("/", UriKind.Relative), HttpCompletionOption.ResponseHeadersRead, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Equal("Hello, World!", content);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Greetings_ReturnsOk_WithSourceGeneratedJson()
    {
        using var created = await _client.PostAsJsonAsync("/greetings", new GreetingRequest("Ada"), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        using var response = await _client.GetAsync(new Uri("/greetings?count=1", UriKind.Relative), HttpCompletionOption.ResponseHeadersRead, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains("\"recipientName\":\"Ada\"", content, StringComparison.Ordinal);
    }

    /// <summary>
    ///     A blank name is the expected failure the result union carries, so the endpoint answers
    ///     with the failure case instead of creating a greeting.
    /// </summary>
    [Fact]
    [Trait("Category", "CI")]
    public async Task Greetings_ReturnsBadRequest_WhenNameIsBlank()
    {
        using var response = await _client.PostAsJsonAsync("/greetings", new GreetingRequest(" "), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        // ASP.NET also answers 400 when the body fails to bind, so assert the reason
        // too. A broken request shape would otherwise pass this test.
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains("A recipient name cannot be blank.", body, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData(3, HttpStatusCode.Created)]
    [InlineData(4, HttpStatusCode.BadRequest)]
    public async Task Greetings_UsesConfiguredNameLimit(int length, HttpStatusCode expectedStatus)
    {
        await using var configuredFactory = CreateLimitedFactory();
        using var client = configuredFactory.CreateClient();
        using var response = await client.PostAsJsonAsync("/greetings", new GreetingRequest(new string('a', length)), TestContext.Current.CancellationToken);

        Assert.Equal(expectedStatus, response.StatusCode);
        var saved = await client.GetFromJsonAsync<Greeting[]>("/greetings", TestContext.Current.CancellationToken);
        Assert.NotNull(saved);
        Assert.Equal(expectedStatus is HttpStatusCode.Created ? 1 : 0, saved.Length);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Greetings_RetainsConfiguredCapacityAndUsesConfiguredDefaultCount()
    {
        await using var configuredFactory = CreateLimitedFactory();
        using var client = configuredFactory.CreateClient();
        foreach (var name in new[] { "A", "B", "C", "D" })
        {
            using var response = await client.PostAsJsonAsync("/greetings", new GreetingRequest(name), TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        var recent = await client.GetFromJsonAsync<Greeting[]>("/greetings?count=3", TestContext.Current.CancellationToken);
        var defaults = await client.GetFromJsonAsync<Greeting[]>("/greetings", TestContext.Current.CancellationToken);

        Assert.NotNull(recent);
        Assert.Equal(["D", "C", "B"], recent.Select(static greeting => greeting.RecipientName), StringComparer.Ordinal);
        Assert.NotNull(defaults);
        Assert.Equal(["D", "C"], defaults.Select(static greeting => greeting.RecipientName), StringComparer.Ordinal);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData(1, HttpStatusCode.OK)]
    [InlineData(3, HttpStatusCode.OK)]
    [InlineData(0, HttpStatusCode.BadRequest)]
    [InlineData(-1, HttpStatusCode.BadRequest)]
    [InlineData(4, HttpStatusCode.BadRequest)]
    [InlineData(int.MaxValue, HttpStatusCode.BadRequest)]
    public async Task Greetings_RejectsCountsOutsideConfiguredRange(int count, HttpStatusCode expectedStatus)
    {
        await using var configuredFactory = CreateLimitedFactory();
        using var client = configuredFactory.CreateClient();
        using var response = await client.GetAsync(new Uri("/greetings?count=" + count.ToString(CultureInfo.InvariantCulture), UriKind.Relative), HttpCompletionOption.ResponseHeadersRead, TestContext.Current.CancellationToken);

        Assert.Equal(expectedStatus, response.StatusCode);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData(128, HttpStatusCode.Created)]
    [InlineData(129, HttpStatusCode.RequestEntityTooLarge)]
    public async Task Greetings_EnforcesConfiguredRequestBodyLimitInKestrel(int bodyLength, HttpStatusCode expectedStatus)
    {
        await using var configuredFactory = CreateLimitedFactory();
        configuredFactory.UseKestrel();
        using var client = configuredFactory.CreateClient();
        using var content = new StringContent("{}" + new string(' ', bodyLength - 2), Encoding.UTF8, "application/json");

        using var response = await client.PostAsync(new Uri("/greetings", UriKind.Relative), content, TestContext.Current.CancellationToken);

        Assert.Equal(expectedStatus, response.StatusCode);
        var saved = await client.GetFromJsonAsync<Greeting[]>("/greetings", TestContext.Current.CancellationToken);
        Assert.NotNull(saved);
        Assert.Equal(expectedStatus is HttpStatusCode.Created ? 1 : 0, saved.Length);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Greetings_RejectsChunkedBodyOverConfiguredLimitInKestrel()
    {
        await using var configuredFactory = CreateLimitedFactory();
        configuredFactory.UseKestrel();
        using var client = configuredFactory.CreateClient();
        using var content = JsonContent.Create(new GreetingRequest(new string('a', 200)));

        using var response = await client.PostAsync(new Uri("/greetings", UriKind.Relative), content, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        var saved = await client.GetFromJsonAsync<Greeting[]>("/greetings", TestContext.Current.CancellationToken);
        Assert.NotNull(saved);
        Assert.Empty(saved);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData(nameof(GreetingOptions.MaxNameLength))]
    [InlineData(nameof(GreetingOptions.MaxRetainedGreetings))]
    [InlineData(nameof(GreetingOptions.MaxRecentCount))]
    [InlineData(nameof(GreetingOptions.DefaultRecentCount))]
    [InlineData(nameof(GreetingOptions.MaxRequestBodyLength))]
    public void Options_RejectNonPositiveGreetingLimits(string property)
    {
        AssertGreetingOptionsRejected(new Dictionary<string, string?>(StringComparer.Ordinal) { [GreetingOptions.SectionName + ":" + property] = "0" });
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Options_RejectDefaultCountAboveMaximumCount()
    {
        AssertGreetingOptionsRejected(new Dictionary<string, string?>(StringComparer.Ordinal) { [GreetingOptions.SectionName + ":" + nameof(GreetingOptions.MaxRecentCount)] = "1" });
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public void Options_ContractAgreesWithRegistration_ForEachLimit(int value)
    {
        var text = value.ToString(CultureInfo.InvariantCulture);
        var properties = new[]
        {
            nameof(GreetingOptions.MaxNameLength),
            nameof(GreetingOptions.MaxRetainedGreetings),
            nameof(GreetingOptions.MaxRecentCount),
            nameof(GreetingOptions.DefaultRecentCount),
            nameof(GreetingOptions.MaxRequestBodyLength)
        };

        foreach (var property in properties)
        {
            var overrides = new Dictionary<string, string?>(StringComparer.Ordinal) { [GreetingOptions.SectionName + ":" + property] = text };
            using var provider = BuildGreetingOptionsProvider(overrides);
            var options = WithLimit(property, value);
            var contractValid = options.HasValidMaxNameLength()
                && options.HasValidMaxRetainedGreetings()
                && options.HasValidMaxRecentCount()
                && options.HasValidDefaultRecentCount()
                && options.HasValidMaxRequestBodyLength();

            var registrationValid = true;
            try
            {
                _ = provider.GetRequiredService<IOptions<GreetingOptions>>().Value;
            }
            catch (OptionsValidationException)
            {
                registrationValid = false;
            }

            Assert.Equal(contractValid, registrationValid);
        }
    }

    private static GreetingOptions WithLimit(string property, int value)
    {
        var options = new GreetingOptions();
        switch (property)
        {
            case nameof(GreetingOptions.MaxNameLength):
                options.MaxNameLength = value;
                break;
            case nameof(GreetingOptions.MaxRetainedGreetings):
                options.MaxRetainedGreetings = value;
                break;
            case nameof(GreetingOptions.MaxRecentCount):
                options.MaxRecentCount = value;
                break;
            case nameof(GreetingOptions.DefaultRecentCount):
                options.DefaultRecentCount = value;
                break;
            case nameof(GreetingOptions.MaxRequestBodyLength):
                options.MaxRequestBodyLength = value;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(property), property, "Unknown limit.");
        }

        return options;
    }

    private static ServiceProvider BuildGreetingOptionsProvider(Dictionary<string, string?> overrides)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(overrides).Build();
        var services = new ServiceCollection();
        _ = services.AddSingleton<IConfiguration>(configuration);
        _ = services.AddGreetingOptions();
        return services.BuildServiceProvider();
    }

    private static void AssertGreetingOptionsRejected(Dictionary<string, string?> overrides)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(overrides).Build();
        var services = new ServiceCollection();
        _ = services.AddSingleton<IConfiguration>(configuration);
        _ = services.AddGreetingOptions();
        using var provider = services.BuildServiceProvider();

        _ = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<GreetingOptions>>().Value);
    }

    private WebApplicationFactory<Program> CreateLimitedFactory()
    {
        return factory.WithWebHostBuilder(static builder =>
            builder.ConfigureAppConfiguration(static (_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>(StringComparer.Ordinal)
                {
                    [GreetingOptions.SectionName + ":" + nameof(GreetingOptions.MaxNameLength)] = "3",
                    [GreetingOptions.SectionName + ":" + nameof(GreetingOptions.MaxRetainedGreetings)] = "3",
                    [GreetingOptions.SectionName + ":" + nameof(GreetingOptions.MaxRecentCount)] = "3",
                    [GreetingOptions.SectionName + ":" + nameof(GreetingOptions.DefaultRecentCount)] = "2",
                    [GreetingOptions.SectionName + ":" + nameof(GreetingOptions.MaxRequestBodyLength)] = "128"
                })));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Health_ReturnsOk()
    {
        using var response = await _client.GetAsync(new Uri("/health", UriKind.Relative), HttpCompletionOption.ResponseHeadersRead, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
