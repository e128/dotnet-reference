using System;
using System.Buffers;
using System.Collections.Generic;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace Corpus;

internal sealed class SharedHelpers
{
    private static readonly string[] Names = ["a", "b"];
    private static readonly HashSet<string> Tags = new() { "x", "y" };
    private static int _counter;
    private readonly Dictionary<string, int> _cache = new(StringComparer.Ordinal);

    internal int Lookup(ReadOnlySpan<char> key)
    {
        return _cache[new string(key)];
    }

    internal int LookupWithString(string key)
    {
        return _cache[key];
    }

    internal static int Separator(string path)
    {
        return path.IndexOfAny(new[] { '/', '\\' });
    }

    internal static bool Vowels(ReadOnlySpan<char> text)
    {
        return text.ContainsAny(SearchValues.Create("aeiou"));
    }

    internal static byte[] Hash(byte[] data)
    {
        return SHA256.Create().ComputeHash(data);
    }

    internal static byte[] HashStatic(byte[] data)
    {
        return SHA256.HashData(data);
    }

    internal static void Increment()
    {
        _counter++;
    }

    internal static void IncrementSafely()
    {
        _ = Interlocked.Increment(ref _counter);
    }

    internal static DateTime NextMonth(DateTime date)
    {
        return date + TimeSpan.FromDays(30);
    }

    internal static DateTime NextWeek(DateTime date)
    {
        return date + TimeSpan.FromDays(7);
    }

    internal static async Task<TimeSpan> ElapsedAsync()
    {
        var start = DateTimeOffset.UtcNow;
        await Task.Delay(1).ConfigureAwait(false);
        return DateTimeOffset.UtcNow - start;
    }

    internal static async Task<TimeSpan> ElapsedWithStopwatchAsync()
    {
        var start = Stopwatch.GetTimestamp();
        await Task.Delay(1).ConfigureAwait(false);
        return Stopwatch.GetElapsedTime(start);
    }

    internal static int Count(in CancellationToken cancellationToken)
    {
        return cancellationToken.IsCancellationRequested ? Names.Length : Tags.Count;
    }

    internal static void Block(Task task)
    {
        task.Wait();
    }
}

[Flags]
internal enum Permission
{
    None = 0,
    Read = 1,
    Write = 2,
    Execute = 3,
}
