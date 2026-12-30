using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using E128.Reference.Core.Models;
using E128.Reference.Core.Repositories;
using Xunit;

namespace E128.Reference.Core.Tests;

public sealed class InMemoryGreetingRepositoryTests
{
    private const int SmallCapacity = 3;

    private static readonly DateTimeOffset BaseTime = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly InMemoryGreetingRepository _repository = new();

    [Fact]
    [Trait("Category", "CI")]
    public async Task SaveAsync_Throws_WhenGreetingIsNull()
    {
        _ = await Assert.ThrowsAsync<ArgumentNullException>(
            async () => await _repository.SaveAsync(null!, TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task SaveAsync_ThrowsAndStoresNothing_WhenTokenIsAlreadyCanceled()
    {
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await _repository.SaveAsync(new Greeting("Hello, World!", "World", BaseTime), source.Token));

        var result = await _repository.GetRecentAsync(10, TestContext.Current.CancellationToken);
        Assert.Empty(result);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task GetRecentAsync_ReturnsEmpty_WhenNoGreetingsSaved()
    {
        var result = await _repository.GetRecentAsync(10, TestContext.Current.CancellationToken);

        Assert.Empty(result);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task SaveAsync_PersistsGreeting_RetrievableViaGetRecent()
    {
        var greeting = new Greeting("Hello, World!", "World", BaseTime);

        await _repository.SaveAsync(greeting, TestContext.Current.CancellationToken);

        var result = await _repository.GetRecentAsync(10, TestContext.Current.CancellationToken);
        var single = Assert.Single(result);
        Assert.Equal(greeting, single);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task GetRecentAsync_ReturnsNewestFirst()
    {
        var older = new Greeting("older", "A", BaseTime.AddMinutes(-5));
        var newer = new Greeting("newer", "B", BaseTime);

        await _repository.SaveAsync(older, TestContext.Current.CancellationToken);
        await _repository.SaveAsync(newer, TestContext.Current.CancellationToken);

        var result = await _repository.GetRecentAsync(10, TestContext.Current.CancellationToken);
        Assert.Equal("newer", result[0].Message);
        Assert.Equal("older", result[1].Message);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task GetRecentAsync_RespectsCountLimit()
    {
        for (var i = 0; i < 5; i++)
        {
            await _repository.SaveAsync(
                new Greeting("msg-" + i.ToString(CultureInfo.InvariantCulture), "X", BaseTime.AddMinutes(i)), TestContext.Current.CancellationToken);
        }

        var result = await _repository.GetRecentAsync(2, TestContext.Current.CancellationToken);

        Assert.Equal(2, result.Count);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData(3, 10, "msg-2,msg-1,msg-0")]
    [InlineData(4, 10, "msg-3,msg-2,msg-1")]
    [InlineData(5, 2, "msg-4,msg-3")]
    [InlineData(6, 10, "msg-5,msg-4,msg-3")]
    [InlineData(8, 10, "msg-7,msg-6,msg-5")]
    public async Task GetRecentAsync_ReturnsNewestRetainedGreetings_WhenCapacityIsReached(int saved, int count, string expected)
    {
        var repository = new InMemoryGreetingRepository(new GreetingOptions { MaxRetainedGreetings = SmallCapacity });
        await SaveMessagesAsync(repository, saved);

        var result = await repository.GetRecentAsync(count, TestContext.Current.CancellationToken);

        Assert.Equal(expected, string.Join(',', result.Select(static greeting => greeting.Message)));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task SaveAsync_DropsOldestGreeting_WhenDefaultCapacityIsExceeded()
    {
        var capacity = new GreetingOptions().MaxRetainedGreetings;
        await SaveMessagesAsync(_repository, capacity + 1);

        var result = await _repository.GetRecentAsync(int.MaxValue, TestContext.Current.CancellationToken);

        Assert.Equal(capacity, result.Count);
        Assert.Equal("msg-" + capacity.ToString(CultureInfo.InvariantCulture), result[0].Message);
        Assert.Equal("msg-1", result[^1].Message);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Constructor_Throws_WhenOptionsIsNull()
    {
        _ = Assert.Throws<ArgumentNullException>(static () => new InMemoryGreetingRepository(null!));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_Throws_WhenCapacityIsNotPositive(int capacity)
    {
        var options = new GreetingOptions { MaxRetainedGreetings = capacity };

        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new InMemoryGreetingRepository(options));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData(int.MinValue)]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(int.MaxValue)]
    public void Constructor_AcceptsExactlyTheCapacitiesTheOptionsContractAccepts(int capacity)
    {
        var options = new GreetingOptions { MaxRetainedGreetings = capacity };

        var accepted = true;
        try
        {
            _ = new InMemoryGreetingRepository(options);
        }
        catch (ArgumentOutOfRangeException)
        {
            accepted = false;
        }

        Assert.Equal(options.HasValidMaxRetainedGreetings(), accepted);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task Repository_MatchesBoundedQueueModel_AfterEverySaveForEveryCount(int capacity)
    {
        var repository = new InMemoryGreetingRepository(new GreetingOptions { MaxRetainedGreetings = capacity });
        var model = new Queue<Greeting>();

        for (var saved = 0; saved < (capacity * 3) + 2; saved++)
        {
            var greeting = UniqueGreeting(saved);
            await repository.SaveAsync(greeting, TestContext.Current.CancellationToken);
            model.Enqueue(greeting);
            if (model.Count > capacity)
            {
                _ = model.Dequeue();
            }

            var newestFirst = model.ToArray();
            Array.Reverse(newestFirst);
            await AssertReadsMatchModelAsync(repository, newestFirst, capacity);
        }
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task SaveAsync_IsThreadSafe_UnderConcurrentWritersAndReaders()
    {
        const int writerCount = 4;
        const int perWriter = 500;
        var errors = new ConcurrentQueue<Exception>();

        Thread StartThread(Action body)
        {
            var thread = new Thread(() =>
            {
                try
                {
                    body();
                }
                catch (InvalidOperationException exception)
                {
                    errors.Enqueue(exception);
                }
                catch (IndexOutOfRangeException exception)
                {
                    errors.Enqueue(exception);
                }
            });
            thread.Start();
            return thread;
        }

        var writers = Enumerable.Range(0, writerCount)
            .Select(_ => StartThread(() =>
            {
                for (var i = 0; i < perWriter; i++)
                {
                    var save = _repository.SaveAsync(new Greeting("msg", "X", BaseTime), TestContext.Current.CancellationToken);
                    Assert.True(save.AsTask().IsCompletedSuccessfully);
                }
            }))
            .ToArray();

        var reader = StartThread(() =>
        {
            for (var i = 0; i < 200; i++)
            {
                var read = _repository.GetRecentAsync(10, TestContext.Current.CancellationToken);
                Assert.True(read.AsTask().IsCompletedSuccessfully);
            }
        });

        foreach (var writer in writers)
        {
            writer.Join();
        }

        reader.Join();

        Assert.Empty(errors);

        var all = await _repository.GetRecentAsync(int.MaxValue, TestContext.Current.CancellationToken);
        Assert.Equal(writerCount * perWriter, all.Count);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ConcurrentReads_PreservePerWriterOrderAndUniqueEntries()
    {
        const int writerCount = 4;
        const int perWriter = 250;
        const int capacity = 16;
        var repository = new InMemoryGreetingRepository(new GreetingOptions { MaxRetainedGreetings = capacity });
        var cancellationToken = TestContext.Current.CancellationToken;
        var snapshots = new ConcurrentQueue<Greeting[]>();

        async Task WriteAsync(int writer)
        {
            for (var i = 0; i < perWriter; i++)
            {
                await Task.Yield();
                await repository.SaveAsync(WriterGreeting(writer, i), cancellationToken);
            }
        }

        async Task ReadAsync()
        {
            for (var i = 0; i < 200; i++)
            {
                await Task.Yield();
                var read = await repository.GetRecentAsync(capacity, cancellationToken);
                snapshots.Enqueue([.. read]);
            }
        }

        await Task.WhenAll(Enumerable.Range(0, writerCount).Select(WriteAsync).Append(ReadAsync()));

        var previousLength = 0;
        foreach (var snapshot in snapshots)
        {
            Assert.Null(FindHistoryViolation(snapshot, perWriter, isFinal: false));
            Assert.InRange(snapshot.Length, previousLength, capacity);
            previousLength = snapshot.Length;
        }

        var final = await repository.GetRecentAsync(int.MaxValue, cancellationToken);
        Assert.Equal(capacity, final.Count);
        Assert.Null(FindHistoryViolation(final, perWriter, isFinal: true));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void FindHistoryViolation_AcceptsLegalHistory_AndRejectsCountPreservingCorruption()
    {
        const int perWriter = 3;
        var legal = new[] { WriterGreeting(0, 2), WriterGreeting(1, 2), WriterGreeting(0, 1) };
        var duplicated = new[] { WriterGreeting(0, 2), WriterGreeting(0, 2), WriterGreeting(0, 1) };
        var reordered = new[] { WriterGreeting(0, 1), WriterGreeting(1, 2), WriterGreeting(0, 2) };
        var staleWriter = new[] { WriterGreeting(0, 2), WriterGreeting(1, 1), WriterGreeting(1, 0) };

        Assert.Null(FindHistoryViolation(legal, perWriter, isFinal: true));
        Assert.NotNull(FindHistoryViolation(duplicated, perWriter, isFinal: false));
        Assert.NotNull(FindHistoryViolation(reordered, perWriter, isFinal: false));
        Assert.Null(FindHistoryViolation(staleWriter, perWriter, isFinal: false));
        Assert.NotNull(FindHistoryViolation(staleWriter, perWriter, isFinal: true));
    }

    private static Greeting UniqueGreeting(int index)
    {
        return new Greeting("msg-" + index.ToString(CultureInfo.InvariantCulture), "X", BaseTime.AddMinutes(index));
    }

    private static Greeting WriterGreeting(int writer, int index)
    {
        return new Greeting(index.ToString(CultureInfo.InvariantCulture), writer.ToString(CultureInfo.InvariantCulture), BaseTime);
    }

    private static async Task AssertReadsMatchModelAsync(InMemoryGreetingRepository repository, Greeting[] newestFirst, int capacity)
    {
        for (var count = -1; count <= capacity + 2; count++)
        {
            var expected = newestFirst[..Math.Clamp(count, 0, newestFirst.Length)];
            var actual = await repository.GetRecentAsync(count, TestContext.Current.CancellationToken);

            Assert.Equal<Greeting>(expected, actual);
        }
    }

    /// <summary>
    ///     Checks a newest-first read against the histories the repository may legally produce when each
    ///     writer saves its own indexes in order: no duplicate entry, and each writer's retained
    ///     entries are consecutive and oldest-first. A final read also ends at each writer's last index.
    /// </summary>
    /// <param name="newestFirst">The greetings a read returned.</param>
    /// <param name="perWriter">The number of greetings each writer saved.</param>
    /// <param name="isFinal">Whether every writer had finished before the read.</param>
    /// <returns>The first violation, or <see langword="null" /> for a legal history.</returns>
    private static string? FindHistoryViolation(IReadOnlyList<Greeting> newestFirst, int perWriter, bool isFinal)
    {
        var seen = new HashSet<(string Writer, string Index)>();
        var lastIndex = new Dictionary<string, int>(StringComparer.Ordinal);

        for (var position = newestFirst.Count - 1; position >= 0; position--)
        {
            var greeting = newestFirst[position];
            if (!int.TryParse(greeting.Message, NumberStyles.None, CultureInfo.InvariantCulture, out var index))
            {
                return $"unexpected entry {greeting.RecipientName}:{greeting.Message}";
            }

            if (!seen.Add((greeting.RecipientName, greeting.Message)))
            {
                return $"duplicate entry {greeting.RecipientName}:{greeting.Message}";
            }

            if (lastIndex.TryGetValue(greeting.RecipientName, out var previous) && index != previous + 1)
            {
                return string.Create(CultureInfo.InvariantCulture, $"writer {greeting.RecipientName} read {index} after {previous}");
            }

            lastIndex[greeting.RecipientName] = index;
        }

        if (isFinal)
        {
            foreach (var (writer, index) in lastIndex)
            {
                if (index != perWriter - 1)
                {
                    return string.Create(CultureInfo.InvariantCulture, $"writer {writer} ended at {index} instead of {perWriter - 1}");
                }
            }
        }

        return null;
    }

    private static async Task SaveMessagesAsync(InMemoryGreetingRepository repository, int saved)
    {
        for (var i = 0; i < saved; i++)
        {
            await repository.SaveAsync(
                new Greeting("msg-" + i.ToString(CultureInfo.InvariantCulture), "X", BaseTime.AddMinutes(i)), TestContext.Current.CancellationToken);
        }
    }
}
