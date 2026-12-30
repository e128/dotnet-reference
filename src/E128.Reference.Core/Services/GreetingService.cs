using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using E128.Reference.Core.Models;
using E128.Reference.Core.Repositories;

namespace E128.Reference.Core.Services;

/// <summary>
///     Default greeting service. Creates greetings and persists them.
/// </summary>
public sealed class GreetingService : IGreetingService
{
    private readonly Greeter _greeter;
    private readonly IGreetingRepository _repository;
    private readonly TimeProvider _timeProvider;
    private readonly int _maxNameLength;

    public GreetingService(Greeter greeter, IGreetingRepository repository, TimeProvider timeProvider)
        : this(greeter, repository, timeProvider, new GreetingOptions())
    {
    }

    public GreetingService(Greeter greeter, IGreetingRepository repository, TimeProvider timeProvider, GreetingOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!options.HasValidMaxNameLength())
        {
            throw new ArgumentOutOfRangeException(nameof(options), "MaxNameLength must be positive.");
        }

        _greeter = greeter;
        _repository = repository;
        _timeProvider = timeProvider;
        _maxNameLength = options.MaxNameLength;
    }

    /// <inheritdoc />
    public Task<GreetingResult> GreetAsync(GreetingRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Name is not null && string.IsNullOrWhiteSpace(request.Name))
        {
            return Task.FromResult<GreetingResult>(new GreetingError("A recipient name cannot be blank."));
        }

        if (request.Name is { } name && name.Length > _maxNameLength)
        {
            return Task.FromResult<GreetingResult>(
                new GreetingError(string.Create(CultureInfo.InvariantCulture, $"A recipient name cannot exceed {_maxNameLength} characters.")));
        }

        var greeting = _greeter.Create(request.Name, _timeProvider.GetUtcNow());
        var save = _repository.SaveAsync(greeting, cancellationToken);

        if (save.IsCompletedSuccessfully)
        {
            return Task.FromResult<GreetingResult>(greeting);
        }

        return AwaitSaveAsync(save, greeting);
    }

    private static async Task<GreetingResult> AwaitSaveAsync(ValueTask save, Greeting greeting)
    {
        await save.ConfigureAwait(false);
        return greeting;
    }
}
