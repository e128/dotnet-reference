using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class TaskWhenEachDiscardedItemAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task UnusedIterationVariable_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskWhenEachDiscardedItemAnalyzer>("""
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading.Tasks;
            class C
            {
                static Task<int> Run(int i) => Task.FromResult(i);

                async Task M(IEnumerable<int> items)
                {
                    await foreach (var {|E128464:item|} in Task.WhenEach(items.Select(Run)))
                    {
                        System.Console.WriteLine("done");
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task DiscardIterationVariable_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskWhenEachDiscardedItemAnalyzer>("""
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading.Tasks;
            class C
            {
                static Task<int> Run(int i) => Task.FromResult(i);

                async Task M(IEnumerable<int> items)
                {
                    await foreach (var {|E128464:_|} in Task.WhenEach(items.Select(Run)))
                    {
                        System.Console.WriteLine("done");
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task LocalTasksObservedOnlyByWhenEach_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskWhenEachDiscardedItemAnalyzer>("""
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading.Tasks;
            class C
            {
                static Task<int> Run(int i) => Task.FromResult(i);

                async Task M(IEnumerable<int> items)
                {
                    var tasks = items.Select(Run).ToList();
                    await foreach (var {|E128464:item|} in Task.WhenEach(tasks))
                    {
                        System.Console.WriteLine("done");
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task LocalTaskArgumentsObservedOnlyByWhenEach_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskWhenEachDiscardedItemAnalyzer>("""
            using System.Threading.Tasks;
            class C
            {
                static Task<int> Run(int i) => Task.FromResult(i);

                async Task M()
                {
                    var first = Run(1);
                    var second = Run(2);
                    await foreach (var {|E128464:item|} in Task.WhenEach(first, second))
                    {
                        System.Console.WriteLine("done");
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task IterationVariableAwaited_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskWhenEachDiscardedItemAnalyzer>("""
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading.Tasks;
            class C
            {
                static Task<int> Run(int i) => Task.FromResult(i);

                async Task M(IEnumerable<int> items)
                {
                    await foreach (var item in Task.WhenEach(items.Select(Run)))
                    {
                        System.Console.WriteLine(await item);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task IterationVariableUsedInsideLambda_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskWhenEachDiscardedItemAnalyzer>("""
            using System;
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading.Tasks;
            class C
            {
                static Task<int> Run(int i) => Task.FromResult(i);

                async Task M(IEnumerable<int> items)
                {
                    await foreach (var item in Task.WhenEach(items.Select(Run)))
                    {
                        Func<Task<int>> read = () => item;
                        await read();
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task LocalTasksObservedAfterLoop_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskWhenEachDiscardedItemAnalyzer>("""
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading.Tasks;
            class C
            {
                static Task<int> Run(int i) => Task.FromResult(i);

                async Task M(IEnumerable<int> items)
                {
                    var tasks = items.Select(Run).ToList();
                    await foreach (var item in Task.WhenEach(tasks))
                    {
                        System.Console.WriteLine("done");
                    }

                    await Task.WhenAll(tasks);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TasksFromParameter_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskWhenEachDiscardedItemAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class C
            {
                async Task M(IEnumerable<Task<int>> tasks)
                {
                    await foreach (var item in Task.WhenEach(tasks))
                    {
                        System.Console.WriteLine("done");
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TasksFromField_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskWhenEachDiscardedItemAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class C
            {
                private readonly List<Task<int>> _tasks = new();

                async Task M()
                {
                    await foreach (var item in Task.WhenEach(_tasks))
                    {
                        System.Console.WriteLine("done");
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task OtherAsyncEnumerable_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskWhenEachDiscardedItemAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class C
            {
                static async IAsyncEnumerable<int> Stream()
                {
                    await Task.Yield();
                    yield return 1;
                }

                async Task M()
                {
                    await foreach (var item in Stream())
                    {
                        System.Console.WriteLine("done");
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NonCallExpression_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskWhenEachDiscardedItemAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class C
            {
                async Task M(IAsyncEnumerable<Task<int>> source)
                {
                    await foreach (var item in source)
                    {
                        System.Console.WriteLine("done");
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CustomWhenEach_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskWhenEachDiscardedItemAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class Tasks
            {
                public static async IAsyncEnumerable<int> WhenEach(int count)
                {
                    await Task.Yield();
                    yield return count;
                }
            }

            class C
            {
                async Task M()
                {
                    await foreach (var item in Tasks.WhenEach(2))
                    {
                        System.Console.WriteLine("done");
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task DeconstructedIterationVariable_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<TaskWhenEachDiscardedItemAnalyzer>("""
            using System.Collections.Generic;
            using System.Threading.Tasks;
            class C
            {
                static async IAsyncEnumerable<(int, int)> Pairs()
                {
                    await Task.Yield();
                    yield return (1, 2);
                }

                async Task M()
                {
                    await foreach (var (left, right) in Pairs())
                    {
                        System.Console.WriteLine("done");
                    }
                }
            }
            """);
    }
}
