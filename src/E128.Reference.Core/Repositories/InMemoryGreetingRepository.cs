using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using E128.Reference.Core.Models;

namespace E128.Reference.Core.Repositories;

/// <summary>
///     In-memory implementation for development and testing. Thread-safe, because the
///     composition root registers it as a singleton.
/// </summary>
/// <remarks>
///     The list is a ring buffer. It holds the newest <c lang="csharp">Min(Count, capacity)</c> greetings.
///     While <c lang="csharp">Count &lt; capacity</c>, <c lang="csharp">_next == Count</c> and it is the append slot.
///     Once <c lang="csharp">Count == capacity</c>, <c lang="csharp">_next</c> is the index of the oldest entry
///     and ranges over <c lang="csharp">[0, capacity)</c>.
///     <c lang="csharp">SaveAsync</c> appends until the list is full, then overwrites the oldest slot.
///     <c lang="csharp">GetRecentAsync</c> walks back from <c lang="csharp">_next - 1</c> and wraps at zero.
/// </remarks>
public sealed class InMemoryGreetingRepository : IGreetingRepository
{
    private readonly Lock _gate = new();
    private readonly List<Greeting> _greetings = [];
    private readonly int _capacity;
    private int _next;

    public InMemoryGreetingRepository()
        : this(new GreetingOptions())
    {
    }

    public InMemoryGreetingRepository(GreetingOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!options.HasValidMaxRetainedGreetings())
        {
            throw new ArgumentOutOfRangeException(nameof(options), "MaxRetainedGreetings must be positive.");
        }

        _capacity = options.MaxRetainedGreetings;
    }

    public ValueTask SaveAsync(Greeting greeting, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(greeting);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            if (_greetings.Count < _capacity)
            {
                _greetings.Add(greeting);
            }
            else
            {
                _greetings[_next] = greeting;
            }

            _next = (_next + 1) % _capacity;
        }

        return ValueTask.CompletedTask;
    }

    public ValueTask<IReadOnlyList<Greeting>> GetRecentAsync(int count, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Greeting[] recent;

        lock (_gate)
        {
            var greetings = _greetings;
            var size = greetings.Count;
            var take = Math.Clamp(count, 0, size);
            recent = new Greeting[take];
            if (take is 0)
            {
                return ValueTask.FromResult<IReadOnlyList<Greeting>>(recent);
            }

            var start = _next - take;
            if (start >= 0)
            {
                greetings.CopyTo(start, recent, 0, take);
            }
            else
            {
                start += size;
                var first = size - start;
                greetings.CopyTo(start, recent, 0, first);
                greetings.CopyTo(0, recent, first, take - first);
            }

            Array.Reverse(recent);
        }

        return ValueTask.FromResult<IReadOnlyList<Greeting>>(recent);
    }
}
