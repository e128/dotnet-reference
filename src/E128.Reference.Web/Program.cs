using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using E128.Reference.Core;
using E128.Reference.Core.Models;
using E128.Reference.Core.Repositories;
using E128.Reference.Core.Services;
using E128.Reference.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateSlimBuilder(args);

builder.Logging.SetMinimumLevel(LogLevel.Warning);

builder.Services.AddGreetingOptions();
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

app.MapGet("/", static (Greeter greeter) => greeter.Greet()).AllowAnonymous();

app.MapPost("/greetings", PostGreetingAsync).AllowAnonymous();

app.MapGet("/greetings", GetGreetingsAsync).AllowAnonymous();

app.MapHealthChecks("/health");

await app.RunAsync();

static async Task<Results<Created<Greeting>, BadRequest<string>, ProblemHttpResult>> PostGreetingAsync(
    GreetingRequest request,
    IGreetingService service,
    CancellationToken cancellationToken)
{
    var result = await service.GreetAsync(request, cancellationToken);

    return result switch
    {
        Greeting greeting => TypedResults.Created(new Uri("/greetings", UriKind.Relative), greeting),
        GreetingError error => TypedResults.BadRequest(error.Message),
        null => TypedResults.Problem("Unknown greeting result.")
    };
}

static async Task<Results<BadRequest<string>, Ok<IReadOnlyList<Greeting>>>> GetGreetingsAsync(
    IGreetingRepository repository,
    IOptions<GreetingOptions> options,
    int? count,
    CancellationToken cancellationToken)
{
    var limits = options.Value;
    var requestedCount = count ?? limits.DefaultRecentCount;
    if (requestedCount < 1 || requestedCount > limits.MaxRecentCount)
    {
        return TypedResults.BadRequest(string.Create(CultureInfo.InvariantCulture, $"The query count must be between 1 and {limits.MaxRecentCount}."));
    }

    var greetings = await repository.GetRecentAsync(requestedCount, cancellationToken);
    return TypedResults.Ok(greetings);
}
