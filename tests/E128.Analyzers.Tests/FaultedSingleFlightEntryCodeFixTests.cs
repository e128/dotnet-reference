using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class FaultedSingleFlightEntryCodeFixTests
{
    private static readonly CodeFixTestOptions Options = CodeFixTestRunner.StrictWarnings;

    private const string WrapperSource = """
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
                                         """;

    private const string WrapperFixed = """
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
                                                    _ = _materializations.TryRemove(key, out _);
                                                    _ = candidate.Completion.TrySetException(ex);
                                                    throw;
                                                }
                                            }
                                        }
                                        """;

    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<FaultedSingleFlightEntryAnalyzer, FaultedSingleFlightEntryCodeFixProvider>(
            source,
            fixedCode,
            options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_RemovesTheFaultedEntryBeforeTrySetException()
    {
        return VerifyFixAsync(WrapperSource, WrapperFixed);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_RemovesADirectTaskCompletionSourceEntry()
    {
        return VerifyFixAsync(
            """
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
            """,
            """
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
                        _ = _pending.TryRemove(key, out _);
                        _ = entry.TrySetException(ex);
                        throw;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_UsesAMemberAccessKeyExpression()
    {
        return VerifyFixAsync(
            """
            using System;
            using System.Collections.Concurrent;
            using System.Threading.Tasks;

            internal sealed class Cache
            {
                private readonly ConcurrentDictionary<string, TaskCompletionSource<string>> _pending = new();

                public async Task<string> GetAsync(Uri target)
                {
                    var entry = _pending.GetOrAdd(
                        target.AbsoluteUri,
                        static _ => new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously));
                    try
                    {
                        await Task.Yield();
                        return target.AbsoluteUri;
                    }
                    catch (Exception ex)
                    {
                        _ = {|E128427:entry.TrySetException(ex)|};
                        throw;
                    }
                }
            }
            """,
            """
            using System;
            using System.Collections.Concurrent;
            using System.Threading.Tasks;

            internal sealed class Cache
            {
                private readonly ConcurrentDictionary<string, TaskCompletionSource<string>> _pending = new();

                public async Task<string> GetAsync(Uri target)
                {
                    var entry = _pending.GetOrAdd(
                        target.AbsoluteUri,
                        static _ => new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously));
                    try
                    {
                        await Task.Yield();
                        return target.AbsoluteUri;
                    }
                    catch (Exception ex)
                    {
                        _ = _pending.TryRemove(target.AbsoluteUri, out _);
                        _ = entry.TrySetException(ex);
                        throw;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheKeyExpressionIsNotRepeatable()
    {
        return CodeFixTestRunner.NoFixAsync<FaultedSingleFlightEntryAnalyzer, FaultedSingleFlightEntryCodeFixProvider>(
            """
            using System;
            using System.Collections.Concurrent;
            using System.Threading.Tasks;

            internal sealed class Cache
            {
                private readonly ConcurrentDictionary<string, TaskCompletionSource<string>> _pending = new();

                public async Task<string> GetAsync(string value)
                {
                    var entry = _pending.GetOrAdd(
                        BuildKey(value),
                        static _ => new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously));
                    try
                    {
                        await Task.Yield();
                        return value;
                    }
                    catch (Exception ex)
                    {
                        _ = {|E128427:entry.TrySetException(ex)|};
                        throw;
                    }
                }

                private static string BuildKey(string value)
                {
                    return value.Trim();
                }
            }
            """,
            Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheKeyLocalIsDeclaredInsideTheTryBlock()
    {
        return CodeFixTestRunner.NoFixAsync<FaultedSingleFlightEntryAnalyzer, FaultedSingleFlightEntryCodeFixProvider>(
            """
            using System;
            using System.Collections.Concurrent;
            using System.Threading.Tasks;

            internal sealed class Cache
            {
                private readonly ConcurrentDictionary<string, TaskCompletionSource<string>> _pending = new();

                public async Task<string> GetAsync(string value)
                {
                    TaskCompletionSource<string> entry = null;
                    try
                    {
                        var key = value.Trim();
                        entry = _pending.GetOrAdd(
                            key,
                            static _ => new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously));
                        await Task.Yield();
                        return key;
                    }
                    catch (Exception ex)
                    {
                        if (entry is not null)
                        {
                            _ = {|E128427:entry.TrySetException(ex)|};
                        }

                        throw;
                    }
                }
            }
            """,
            Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTrySetExceptionIsInABracelessIfBody()
    {
        return CodeFixTestRunner.NoFixAsync<FaultedSingleFlightEntryAnalyzer, FaultedSingleFlightEntryCodeFixProvider>(
            """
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
                        if (entry is not null) _ = {|E128427:entry.TrySetException(ex)|};
                        throw;
                    }
                }
            }
            """,
            Options);
    }
}
