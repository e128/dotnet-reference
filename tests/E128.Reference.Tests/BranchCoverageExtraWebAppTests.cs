using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using E128.Reference.Core.Models;
using E128.Reference.Core.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace E128.Reference.Tests;

public sealed class BranchCoverageExtraWebAppTests : IClassFixture<WebApplicationFactory<Program>>, IDisposable
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public BranchCoverageExtraWebAppTests(WebApplicationFactory<Program> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        _factory = factory.WithWebHostBuilder(static builder =>
            builder.ConfigureServices(static services =>
            {
                _ = services.RemoveAll<IGreetingService>();
                _ = services.AddSingleton<IGreetingService>(new NullGreetingService());
            }));
        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task PostGreeting_ReturnsProblem_WhenServiceReturnsNullResult()
    {
        using var response = await _client.PostAsJsonAsync(
            "/greetings",
            new GreetingRequest("Ada"),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
    }

    private sealed class NullGreetingService : IGreetingService
    {
        public Task<GreetingResult> GreetAsync(GreetingRequest request, CancellationToken cancellationToken)
        {
            _ = request;
            _ = cancellationToken;
            return Task.FromResult<GreetingResult>(default);
        }
    }
}
