using System;
using System.Globalization;
using System.Threading;
using E128.Reference.Core;
using E128.Reference.Core.Models;
using E128.Reference.Core.Repositories;
using E128.Reference.Core.Services;
using E128.Reference.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateSlimBuilder(args);

builder.Logging.SetMinimumLevel(LogLevel.Warning);

builder.Services.AddOptions<GreetingOptions>()
    .BindConfiguration(GreetingOptions.SectionName)
    .Validate(static options => options.MaxNameLength > 0, "The maximum name length must be positive.")
    .Validate(static options => options.MaxRetainedGreetings > 0, "The retained greeting capacity must be positive.")
    .Validate(static options => options.MaxRecentCount > 0, "The maximum query count must be positive.")
    .Validate(static options => options.DefaultRecentCount > 0 && options.DefaultRecentCount <= options.MaxRecentCount,
        "The default query count must be positive and at most the maximum query count.")
    .Validate(static options => options.MaxRequestBodyLength > 0, "The request body size limit must be positive.")
    .ValidateOnStart();
builder.Services.AddOptions<KestrelServerOptions>()
    .Configure<IOptions<GreetingOptions>>(static (server, limits) => server.Limits.MaxRequestBodySize = limits.Value.MaxRequestBodyLength);
builder.Services.AddSingleton<Greeter>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IGreetingRepository>(static services =>
    new InMemoryGreetingRepository(services.GetRequiredService<IOptions<GreetingOptions>>().Value));
builder.Services.AddSingleton<IGreetingService>(static services =>
    new GreetingService(services.GetRequiredService<Greeter>(), services.GetRequiredService<IGreetingRepository>(),
        services.GetRequiredService<TimeProvider>(), services.GetRequiredService<IOptions<GreetingOptions>>().Value));
builder.Services.AddHealthChecks();
builder.Services.ConfigureHttpJsonOptions(static options =>
    options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppJsonContext.Default));

var app = builder.Build();

app.MapGet("/", static (Greeter greeter) => greeter.Greet());

app.MapPost("/greetings", static async (GreetingRequest request, IGreetingService service, CancellationToken cancellationToken) =>
{
    var result = await service.GreetAsync(request, cancellationToken);

    return result switch
    {
        Greeting greeting => Results.Created(new Uri("/greetings", UriKind.Relative), greeting),
        GreetingError error => Results.BadRequest(error.Message),
        null => Results.Problem("Unknown greeting result.")
    };
});

app.MapGet("/greetings", static async (IGreetingRepository repository, IOptions<GreetingOptions> options, int? count, CancellationToken cancellationToken) =>
{
    var limits = options.Value;
    var requestedCount = count ?? limits.DefaultRecentCount;
    if (requestedCount < 1 || requestedCount > limits.MaxRecentCount)
    {
        return Results.BadRequest(string.Create(CultureInfo.InvariantCulture, $"The query count must be between 1 and {limits.MaxRecentCount}."));
    }

    var greetings = await repository.GetRecentAsync(requestedCount, cancellationToken);
    return Results.Ok(greetings);
});

app.MapHealthChecks("/health");

await app.RunAsync();
