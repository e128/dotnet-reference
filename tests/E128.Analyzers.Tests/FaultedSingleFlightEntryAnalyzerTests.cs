using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class FaultedSingleFlightEntryAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<FaultedSingleFlightEntryAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFaultedEntryStaysInTheMap()
    {
        return VerifyAsync("""
                           using System;
                           using System.Collections.Concurrent;
                           using System.Threading.Tasks;

                           internal sealed class Candidate
                           {
                               public TaskCompletionSource<string> Completion { get; } =
                                   new(TaskCreationOptions.RunContinuationsAsynchronously);
                           }

                           internal sealed class Cache
                           {
                               private readonly ConcurrentDictionary<string, Candidate> _materializations = new();

                               public async Task<string> MaterializeAsync(string key)
                               {
                                   var candidate = _materializations.GetOrAdd(key, static _ => new Candidate());
                                   try
                                   {
                                       await Task.Yield();
                                       return key;
                                   }
                                   catch (Exception ex)
                                   {
                                       _ = {|E128427:candidate.Completion.TrySetException(ex)|};
                                       throw;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenDirectTaskCompletionSourceStaysInTheMap()
    {
        return VerifyAsync("""
                           using System;
                           using System.Collections.Concurrent;
                           using System.Threading.Tasks;

                           internal sealed class Cache
                           {
                               private readonly ConcurrentDictionary<string, TaskCompletionSource<string>> _pending = new();

                               public async Task<string> GetAsync(string key)
                               {
                                   var entry = _pending.GetOrAdd(
                                       key,
                                       static _ => new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously));
                                   try
                                   {
                                       await Task.Yield();
                                       return key;
                                   }
                                   catch (Exception ex)
                                   {
                                       _ = {|E128427:entry.TrySetException(ex)|};
                                       throw;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenCatchRemovesTheEntry()
    {
        return VerifyAsync("""
                           using System;
                           using System.Collections.Concurrent;
                           using System.Threading.Tasks;

                           internal sealed class Candidate
                           {
                               public TaskCompletionSource<string> Completion { get; } =
                                   new(TaskCreationOptions.RunContinuationsAsynchronously);
                           }

                           internal sealed class Cache
                           {
                               private readonly ConcurrentDictionary<string, Candidate> _materializations = new();

                               public async Task<string> MaterializeAsync(string key)
                               {
                                   var candidate = _materializations.GetOrAdd(key, static _ => new Candidate());
                                   try
                                   {
                                       await Task.Yield();
                                       return key;
                                   }
                                   catch (Exception ex)
                                   {
                                       _ = candidate.Completion.TrySetException(ex);
                                       _ = _materializations.TryRemove(key, out _);
                                       throw;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenCatchReplacesTheEntry()
    {
        return VerifyAsync("""
                           using System;
                           using System.Collections.Concurrent;
                           using System.Threading.Tasks;

                           internal sealed class Candidate
                           {
                               public TaskCompletionSource<string> Completion { get; } =
                                   new(TaskCreationOptions.RunContinuationsAsynchronously);
                           }

                           internal sealed class Cache
                           {
                               private readonly ConcurrentDictionary<string, Candidate> _materializations = new();

                               public async Task<string> MaterializeAsync(string key)
                               {
                                   var candidate = _materializations.GetOrAdd(key, static _ => new Candidate());
                                   try
                                   {
                                       await Task.Yield();
                                       return key;
                                   }
                                   catch (Exception ex)
                                   {
                                       _materializations[key] = new Candidate();
                                       _ = candidate.Completion.TrySetException(ex);
                                       throw;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenCatchDoesNotRethrow()
    {
        return VerifyAsync("""
                           using System;
                           using System.Collections.Concurrent;
                           using System.Threading.Tasks;

                           internal sealed class Candidate
                           {
                               public TaskCompletionSource<string> Completion { get; } =
                                   new(TaskCreationOptions.RunContinuationsAsynchronously);
                           }

                           internal sealed class Cache
                           {
                               private readonly ConcurrentDictionary<string, Candidate> _materializations = new();

                               public async Task<string> MaterializeAsync(string key)
                               {
                                   var candidate = _materializations.GetOrAdd(key, static _ => new Candidate());
                                   try
                                   {
                                       await Task.Yield();
                                       return key;
                                   }
                                   catch (Exception ex)
                                   {
                                       _ = candidate.Completion.TrySetException(ex);
                                       return string.Empty;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenEntryIsNotReadFromTheMap()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           internal sealed class Cache
                           {
                               public Task<string> GetAsync(TaskCompletionSource<string> entry)
                               {
                                   try
                                   {
                                       return Task.FromResult(string.Empty);
                                   }
                                   catch (Exception ex)
                                   {
                                       _ = entry.TrySetException(ex);
                                       throw;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenMapIsNotAConcurrentDictionary()
    {
        return VerifyAsync("""
                           using System;
                           using System.Collections.Generic;
                           using System.Threading.Tasks;

                           internal sealed class Candidate
                           {
                               public TaskCompletionSource<string> Completion { get; } =
                                   new(TaskCreationOptions.RunContinuationsAsynchronously);
                           }

                           internal sealed class Cache
                           {
                               private readonly Dictionary<string, Candidate> _materializations = new();

                               public async Task<string> MaterializeAsync(string key)
                               {
                                   var candidate = _materializations[key];
                                   try
                                   {
                                       await Task.Yield();
                                       return key;
                                   }
                                   catch (Exception ex)
                                   {
                                       _ = candidate.Completion.TrySetException(ex);
                                       throw;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenCatchCommentDeclaresFailureMemoization()
    {
        return VerifyAsync("""
                           using System;
                           using System.Collections.Concurrent;
                           using System.Threading.Tasks;

                           internal sealed class Candidate
                           {
                               public TaskCompletionSource<string> Completion { get; } =
                                   new(TaskCreationOptions.RunContinuationsAsynchronously);
                           }

                           internal sealed class Cache
                           {
                               private readonly ConcurrentDictionary<string, Candidate> _materializations = new();

                               public async Task<string> MaterializeAsync(string key)
                               {
                                   var candidate = _materializations.GetOrAdd(key, static _ => new Candidate());
                                   try
                                   {
                                       await Task.Yield();
                                       return key;
                                   }
                                   // Failure memoization is intentional.
                                   catch (Exception ex)
                                   {
                                       _ = candidate.Completion.TrySetException(ex);
                                       throw;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenTrySetExceptionTargetsAFreshSource()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           internal sealed class Cache
                           {
                               public Task<string> GetAsync()
                               {
                                   var entry = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                                   try
                                   {
                                       return Task.FromResult(string.Empty);
                                   }
                                   catch (Exception ex)
                                   {
                                       _ = entry.TrySetException(ex);
                                       throw;
                                   }
                               }
                           }
                           """);
    }
}
