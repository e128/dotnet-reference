using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using E128.Reference.Core.Models;
using E128.Reference.Core.Repositories;
using E128.Reference.Core.Services;
using Xunit;

namespace E128.Reference.Core.Tests;

public sealed class GreetingServiceTests
{
    private const int SmallMaxNameLength = 3;

    private static readonly DateTimeOffset FixedTime = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly InMemoryGreetingRepository _repository = new();
    private readonly GreetingService _service;

    public GreetingServiceTests()
    {
        var timeProvider = new FixedTimeProvider(FixedTime);
        _service = new GreetingService(new Greeter(), _repository, timeProvider);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task GreetAsync_Throws_WhenRequestIsNull()
    {
        return Assert.ThrowsAsync<ArgumentNullException>(CallGreetAsync);

        Task CallGreetAsync() => _service.GreetAsync(null!, TestContext.Current.CancellationToken);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task GreetAsync_ReturnsGreeting_WithDefaultName()
    {
        var result = await _service.GreetAsync(new GreetingRequest(), TestContext.Current.CancellationToken);
        var greeting = GreetingOf(result);

        Assert.Equal("Hello, World!", greeting.Message);
        Assert.Equal("World", greeting.RecipientName);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task GreetAsync_ReturnsGreeting_WithCustomName()
    {
        var result = await _service.GreetAsync(new GreetingRequest("Claude"), TestContext.Current.CancellationToken);
        var greeting = GreetingOf(result);

        Assert.Equal("Hello, Claude!", greeting.Message);
        Assert.Equal("Claude", greeting.RecipientName);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task GreetAsync_UsesTimeProvider_ForTimestamp()
    {
        var result = await _service.GreetAsync(new GreetingRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(FixedTime, GreetingOf(result).CreatedAt);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task GreetAsync_PersistsGreeting_ToRepository()
    {
        _ = await _service.GreetAsync(new GreetingRequest("Test"), TestContext.Current.CancellationToken);

        var saved = await _repository.GetRecentAsync(1, TestContext.Current.CancellationToken);
        var single = Assert.Single(saved);
        Assert.Equal("Hello, Test!", single.Message);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task GreetAsync_ReturnsFailure_WhenNameIsMissing()
    {
        var result = await _service.GreetAsync(new GreetingRequest(" "), TestContext.Current.CancellationToken);

        var error = result switch
        {
            GreetingError failure => failure,
            Greeting => null,
            null => null,
        };

        _ = Assert.IsType<GreetingError>(error);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task GreetAsync_ReturnsGreeting_WhenNameIsAtDefaultMaximumLength()
    {
        var name = new string('a', new GreetingOptions().MaxNameLength);

        var result = await _service.GreetAsync(new GreetingRequest(name), TestContext.Current.CancellationToken);

        Assert.Equal(name, GreetingOf(result).RecipientName);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task GreetAsync_ReturnsFailureAndSavesNothing_WhenNameExceedsDefaultMaximumLength()
    {
        var name = new string('a', new GreetingOptions().MaxNameLength + 1);

        var result = await _service.GreetAsync(new GreetingRequest(name), TestContext.Current.CancellationToken);

        Assert.Equal("A recipient name cannot exceed 256 characters.", ErrorOf(result).Message);
        Assert.Empty(await _repository.GetRecentAsync(1, TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task GreetAsync_SavesGreeting_WhenNameIsAtConfiguredMaximumLength()
    {
        var service = CreateService(new GreetingOptions { MaxNameLength = SmallMaxNameLength });
        var name = new string('a', SmallMaxNameLength);

        var result = await service.GreetAsync(new GreetingRequest(name), TestContext.Current.CancellationToken);

        Assert.Equal(name, GreetingOf(result).RecipientName);
        _ = Assert.Single(await _repository.GetRecentAsync(10, TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task GreetAsync_ReturnsFailureAndSavesNothing_WhenNameExceedsConfiguredMaximumLength()
    {
        var service = CreateService(new GreetingOptions { MaxNameLength = SmallMaxNameLength });
        var name = new string('a', SmallMaxNameLength + 1);

        var result = await service.GreetAsync(new GreetingRequest(name), TestContext.Current.CancellationToken);

        Assert.Equal("A recipient name cannot exceed 3 characters.", ErrorOf(result).Message);
        Assert.Empty(await _repository.GetRecentAsync(10, TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task GreetAsync_AwaitsPendingSave_BeforeReturningGreeting()
    {
        var repository = new PendingSaveRepository();
        var service = new GreetingService(new Greeter(), repository, new FixedTimeProvider(FixedTime));
        var pending = service.GreetAsync(new GreetingRequest("Ada"), TestContext.Current.CancellationToken);

        Assert.False(pending.IsCompleted);
        Assert.NotNull(repository.SavedGreeting);

        repository.Complete();

        var result = await pending;
        Assert.Equal("Hello, Ada!", GreetingOf(result).Message);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Constructor_Throws_WhenOptionsIsNull()
    {
        _ = Assert.Throws<ArgumentNullException>(() => CreateService(null!));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_Throws_WhenMaximumNameLengthIsNotPositive(int maxNameLength)
    {
        var options = new GreetingOptions { MaxNameLength = maxNameLength };

        _ = Assert.Throws<ArgumentOutOfRangeException>(() => CreateService(options));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData(int.MinValue)]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(int.MaxValue)]
    public void Constructor_AcceptsExactlyTheLengthsTheOptionsContractAccepts(int maxNameLength)
    {
        var options = new GreetingOptions { MaxNameLength = maxNameLength };

        var accepted = true;
        try
        {
            _ = CreateService(options);
        }
        catch (ArgumentOutOfRangeException)
        {
            accepted = false;
        }

        Assert.Equal(options.HasValidMaxNameLength(), accepted);
    }

    private GreetingService CreateService(GreetingOptions options)
    {
        return new GreetingService(new Greeter(), _repository, new FixedTimeProvider(FixedTime), options);
    }

    /// <summary>
    ///     Projects the failure case out of the result union. A success case fails the test.
    /// </summary>
    /// <param name="result">The result union.</param>
    /// <returns>The failure.</returns>
    private static GreetingError ErrorOf(GreetingResult result)
    {
        var error = result switch
        {
            GreetingError failure => failure,
            Greeting => null,
            null => null,
        };

        return Assert.IsType<GreetingError>(error);
    }

    /// <summary>
    ///     Projects the success case out of the result union. A failure case fails the test.
    /// </summary>
    /// <param name="result">The result union.</param>
    /// <returns>The greeting.</returns>
    private static Greeting GreetingOf(GreetingResult result)
    {
        var greeting = result switch
        {
            Greeting ok => ok,
            GreetingError => null,
            null => null,
        };

        return Assert.IsType<Greeting>(greeting);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow()
        {
            return utcNow;
        }
    }

    private sealed class PendingSaveRepository : IGreetingRepository
    {
        private readonly TaskCompletionSource<bool> _saved = new(TaskCreationOptions.RunContinuationsAsynchronously);

        internal Greeting? SavedGreeting { get; private set; }

        public ValueTask SaveAsync(Greeting greeting, CancellationToken cancellationToken)
        {
            SavedGreeting = greeting;
            return new ValueTask(_saved.Task);
        }

        public ValueTask<IReadOnlyList<Greeting>> GetRecentAsync(int count, CancellationToken cancellationToken)
        {
            IReadOnlyList<Greeting> recent = count > 0 && SavedGreeting is { } greeting
                ? [greeting]
                : [];
            return ValueTask.FromResult(recent);
        }

        internal void Complete()
        {
            _ = _saved.TrySetResult(true);
        }
    }
}
