using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ParallelBodyCollectionMutationAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task ForEachAddsToCapturedList_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<ParallelBodyCollectionMutationAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class C
            {
                void M(int[] items)
                {
                    var results = new List<int>();
                    Parallel.ForEach(items, item =>
                    {
                        {|E128467:results.Add(item)|};
                    });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ForWritesCapturedDictionary_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<ParallelBodyCollectionMutationAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class C
            {
                void M()
                {
                    var map = new Dictionary<int, int>();
                    Parallel.For(0, 10, i =>
                    {
                        {|E128467:map.TryAdd(i, i)|};
                    });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task InvokeMutatesFieldSet_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<ParallelBodyCollectionMutationAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class C
            {
                private readonly HashSet<int> _seen = new();

                void M()
                {
                    Parallel.Invoke(
                        () => { {|E128467:_seen.Add(1)|}; },
                        () => { {|E128467:_seen.Add(2)|}; });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task InvokeWithIndependentCollections_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ParallelBodyCollectionMutationAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class C
            {
                void M()
                {
                    var first = new List<int>();
                    var second = new List<int>();
                    Parallel.Invoke(() => first.Add(1), () => second.Add(2));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ForEachAsyncEnqueues_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<ParallelBodyCollectionMutationAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading;
            using System.Threading.Tasks;
            class C
            {
                async Task M(int[] items)
                {
                    var queue = new Queue<int>();
                    await Parallel.ForEachAsync(items, async (item, token) =>
                    {
                        await Task.Yield();
                        {|E128467:queue.Enqueue(item)|};
                    });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task MutationInsideLock_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ParallelBodyCollectionMutationAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class C
            {
                void M(int[] items)
                {
                    var results = new List<int>();
                    Parallel.ForEach(items, item =>
                    {
                        lock (results)
                        {
                            results.Add(item);
                        }
                    });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CollectionDeclaredInsideBody_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ParallelBodyCollectionMutationAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class C
            {
                void M(int[] items)
                {
                    Parallel.ForEach(items, item =>
                    {
                        var local = new List<int>();
                        local.Add(item);
                    });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ThreadLocalState_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ParallelBodyCollectionMutationAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class C
            {
                void M()
                {
                    Parallel.For<List<int>>(
                        0,
                        10,
                        () => new List<int>(),
                        (i, state, local) =>
                        {
                            local.Add(i);
                            return local;
                        },
                        local => { });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ConcurrentCollection_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ParallelBodyCollectionMutationAnalyzer>("""
            using System.Collections.Concurrent;
            using System.Threading.Tasks;
            class C
            {
                void M(int[] items)
                {
                    var results = new ConcurrentBag<int>();
                    Parallel.ForEach(items, item =>
                    {
                        results.Add(item);
                    });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ReadOnlyCall_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ParallelBodyCollectionMutationAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class C
            {
                void M(int[] items, HashSet<int> known)
                {
                    Parallel.ForEach(items, item =>
                    {
                        known.Contains(item);
                    });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task MutationOutsideParallelBody_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ParallelBodyCollectionMutationAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class C
            {
                void M(int[] items)
                {
                    var results = new List<int>();
                    results.Add(1);
                    Parallel.ForEach(items, item => { });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task MutationInNestedLambda_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ParallelBodyCollectionMutationAnalyzer>("""
            using System;
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class C
            {
                void M(int[] items)
                {
                    var results = new List<int>();
                    Parallel.ForEach(items, item =>
                    {
                        Action later = () => results.Add(item);
                    });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NonLambdaArguments_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ParallelBodyCollectionMutationAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class C
            {
                static void Work(int item)
                {
                }

                void M(int[] items)
                {
                    Parallel.ForEach(items, Work);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CustomParallelType_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ParallelBodyCollectionMutationAnalyzer>("""
            using System;
            using System.Collections.Generic;
            class Parallel
            {
                public static void ForEach(int[] items, Action<int> body)
                {
                }
            }

            class C
            {
                void M(int[] items)
                {
                    var results = new List<int>();
                    Parallel.ForEach(items, item => results.Add(item));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task OtherMethodName_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ParallelBodyCollectionMutationAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class C
            {
                void M()
                {
                    var results = new List<int>();
                    Task.Run(() => results.Add(1));
                }
            }
            """);
    }
}
