using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class WhenAnyDrainLoopAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task LocalListDrainedWithWhenAny_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<WhenAnyDrainLoopAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class C
            {
                async Task M()
                {
                    var pending = new List<Task<int>> { Task.FromResult(1) };
                    while (pending.Count > 0)
                    {
                        var done = await {|E128469:Task.WhenAny(pending)|};
                        pending.Remove(done);
                        System.Console.WriteLine(await done);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NonGenericTaskListDrained_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<WhenAnyDrainLoopAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class C
            {
                private readonly List<Task> _pending = new();

                async Task M()
                {
                    while (_pending.Count != 0)
                    {
                        var done = await {|E128469:Task.WhenAny(_pending)|};
                        _pending.Remove(done);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ThrottleAndRefillLoops_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<WhenAnyDrainLoopAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class C
            {
                async Task M(List<Task> pending, Queue<Task> waiting, int limit)
                {
                    while (pending.Count >= limit)
                    {
                        var done = await Task.WhenAny(pending);
                        pending.Remove(done);
                    }

                    while (pending.Count > 0)
                    {
                        var done = await Task.WhenAny(pending);
                        pending.Remove(done);
                        if (waiting.TryDequeue(out var next))
                            pending.Add(next);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task WhenAnyWithoutRemove_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<WhenAnyDrainLoopAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class C
            {
                async Task M()
                {
                    var pending = new List<Task<int>> { Task.FromResult(1) };
                    while (pending.Count > 0)
                    {
                        var done = await Task.WhenAny(pending);
                        System.Console.WriteLine(await done);
                        pending.Clear();
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RemoveFromDifferentList_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<WhenAnyDrainLoopAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class C
            {
                async Task M()
                {
                    var pending = new List<Task<int>> { Task.FromResult(1) };
                    var finished = new List<Task<int>>();
                    while (pending.Count > 0)
                    {
                        var done = await Task.WhenAny(pending);
                        finished.Remove(done);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ConditionIgnoresList_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<WhenAnyDrainLoopAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class C
            {
                async Task M(bool running)
                {
                    var pending = new List<Task<int>> { Task.FromResult(1) };
                    while (running)
                    {
                        var done = await Task.WhenAny(pending);
                        pending.Remove(done);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task WhenAnyOutsideLoop_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<WhenAnyDrainLoopAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class C
            {
                async Task M()
                {
                    var pending = new List<Task<int>> { Task.FromResult(1) };
                    var done = await Task.WhenAny(pending);
                    pending.Remove(done);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RemoveInNestedLambda_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<WhenAnyDrainLoopAnalyzer>("""
            using System;
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class C
            {
                async Task M()
                {
                    var pending = new List<Task<int>> { Task.FromResult(1) };
                    while (pending.Count > 0)
                    {
                        var done = await Task.WhenAny(pending);
                        Action later = () => pending.Remove(done);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CustomWhenAny_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<WhenAnyDrainLoopAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class Tasks
            {
                public static Task<Task<int>> WhenAny(List<Task<int>> tasks) => Task.FromResult(tasks[0]);
            }

            class C
            {
                async Task M()
                {
                    var pending = new List<Task<int>> { Task.FromResult(1) };
                    while (pending.Count > 0)
                    {
                        var done = await Tasks.WhenAny(pending);
                        pending.Remove(done);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task WhenEachUnavailable_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<WhenAnyDrainLoopAnalyzer>(
            """
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class C
            {
                async Task M()
                {
                    var pending = new List<Task<int>> { Task.FromResult(1) };
                    while (pending.Count > 0)
                    {
                        var done = await Task.WhenAny(pending);
                        pending.Remove(done);
                    }
                }
            }
            """,
            options: new AnalyzerTestOptions { References = ReferenceAssemblies.NetStandard.NetStandard20 });
    }
}
