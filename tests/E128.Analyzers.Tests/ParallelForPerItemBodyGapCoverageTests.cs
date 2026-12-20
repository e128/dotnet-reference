using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ParallelForPerItemBodyGapCoverageTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheBodyAssignsAnElementIndexedByTheParameter()
    {
        return AnalyzerTestRunner.VerifyAsync<ParallelForPerItemBodyAnalyzer>("""
            using System.Threading.Tasks;
            class C
            {
                int[] items = new int[] { 1, 2, 3 };

                void M()
                {
                    {|E128233:Parallel.For(0, items.Length, i => items[i] = i)|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheBodyPassesAnElementByReference()
    {
        return AnalyzerTestRunner.VerifyAsync<ParallelForPerItemBodyAnalyzer>("""
            using System.Threading;
            using System.Threading.Tasks;
            class C
            {
                int[] items = new int[] { 1, 2, 3 };

                void M()
                {
                    {|E128233:Parallel.For(0, items.Length, i => Interlocked.Increment(ref items[i]))|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenForComesFromUsingStatic()
    {
        return AnalyzerTestRunner.VerifyAsync<ParallelForPerItemBodyAnalyzer>("""
            using System.Threading.Tasks;
            using static System.Threading.Tasks.Parallel;
            class C
            {
                int total;
                int[] items = new int[] { 1, 2, 3 };

                void M()
                {
                    For(0, items.Length, i => total += items[i]);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCallIsForEachWithThreeArguments()
    {
        return AnalyzerTestRunner.VerifyAsync<ParallelForPerItemBodyAnalyzer>("""
            using System.Threading.Tasks;
            class C
            {
                int total;
                int[] items = new int[] { 1, 2, 3 };

                void M()
                {
                    Parallel.ForEach(items, new ParallelOptions(), item => total += item);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBodyIsADelegateVariable()
    {
        return AnalyzerTestRunner.VerifyAsync<ParallelForPerItemBodyAnalyzer>("""
            using System;
            using System.Threading.Tasks;
            class C
            {
                int total;
                int[] items = new int[] { 1, 2, 3 };

                void M()
                {
                    Action<int> work = i => total += items[i];
                    Parallel.For(0, items.Length, work);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheBodyIsAMethodGroupWithLoopState()
    {
        return AnalyzerTestRunner.VerifyAsync<ParallelForPerItemBodyAnalyzer>("""
            using System.Threading.Tasks;
            class C
            {
                int[] items = new int[] { 1, 2, 3 };

                void M()
                {
                    {|E128233:Parallel.For(0, items.Length, Work)|};
                }

                void Work(int index, ParallelLoopState state)
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheBodyIsAnAsyncVoidMethodGroup()
    {
        return AnalyzerTestRunner.VerifyAsync<ParallelForPerItemBodyAnalyzer>("""
            using System.Threading.Tasks;
            class C
            {
                int[] items = new int[] { 1, 2, 3 };

                void M()
                {
                    {|E128233:Parallel.For(0, items.Length, WorkAsync)|};
                }

                async void WorkAsync(int index)
                {
                    await Task.Yield();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AsyncVoidMethodGroup_OffersNoAction()
    {
        return CodeFixTestRunner.NoFixAsync<ParallelForPerItemBodyAnalyzer, ParallelForPerItemBodyCodeFixProvider>(
            """
            using System.Threading.Tasks;
            class C
            {
                int[] items = new int[] { 1, 2, 3 };

                void M()
                {
                    {|E128233:Parallel.For(0, items.Length, WorkAsync)|};
                }

                async void WorkAsync(int index)
                {
                    await Task.Yield();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_PartitionerMemberInScope_OffersNoAction()
    {
        return CodeFixTestRunner.NoFixAsync<ParallelForPerItemBodyAnalyzer, ParallelForPerItemBodyCodeFixProvider>(
            """
            using System.Threading.Tasks;
            class C
            {
                int total;
                int[] items = new int[] { 1, 2, 3 };

                int Partitioner { get; }

                void M()
                {
                    {|E128233:Parallel.For(0, items.Length, i => total += items[i])|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_MethodGroupWithLoopState_KeepsTheStateArgument()
    {
        return CodeFixTestRunner.RunAsync<ParallelForPerItemBodyAnalyzer, ParallelForPerItemBodyCodeFixProvider>(
            """
            using System.Threading.Tasks;
            class C
            {
                int[] items = new int[] { 1, 2, 3 };

                void M()
                {
                    {|E128233:Parallel.For(0, items.Length, Work)|};
                }

                void Work(int index, ParallelLoopState state)
                {
                }
            }
            """,
            """
            using System.Collections.Concurrent;
            using System.Threading.Tasks;
            class C
            {
                int[] items = new int[] { 1, 2, 3 };

                void M()
                {
                    Parallel.ForEach(Partitioner.Create(0, items.Length), (range, state) =>
                    {
                        for (int index = range.Item1; index < range.Item2; index++)
                        {
                            Work(index, state);
                        }
                    });
                }

                void Work(int index, ParallelLoopState state)
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_MethodGroupWithLoopState_RenamesAStateNameInScope()
    {
        return CodeFixTestRunner.RunAsync<ParallelForPerItemBodyAnalyzer, ParallelForPerItemBodyCodeFixProvider>(
            """
            using System.Threading.Tasks;
            class C
            {
                int total;
                int[] items = new int[] { 1, 2, 3 };

                void M()
                {
                    var state = 5;
                    {|E128233:Parallel.For(0, items.Length, Work)|};
                    total += state;
                }

                void Work(int index, ParallelLoopState loopState)
                {
                }
            }
            """,
            """
            using System.Collections.Concurrent;
            using System.Threading.Tasks;
            class C
            {
                int total;
                int[] items = new int[] { 1, 2, 3 };

                void M()
                {
                    var state = 5;
                    Parallel.ForEach(Partitioner.Create(0, items.Length), (range, state1) =>
                    {
                        for (int index = range.Item1; index < range.Item2; index++)
                        {
                            Work(index, state1);
                        }
                    });
                    total += state;
                }

                void Work(int index, ParallelLoopState loopState)
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_LongMethodGroupWithLoopState_UsesALongLoopVariable()
    {
        return CodeFixTestRunner.RunAsync<ParallelForPerItemBodyAnalyzer, ParallelForPerItemBodyCodeFixProvider>(
            """
            using System.Threading.Tasks;
            class C
            {
                int[] items = new int[] { 1, 2, 3 };

                void M()
                {
                    {|E128233:Parallel.For(0L, items.LongLength, Work)|};
                }

                void Work(long index, ParallelLoopState state)
                {
                }
            }
            """,
            """
            using System.Collections.Concurrent;
            using System.Threading.Tasks;
            class C
            {
                int[] items = new int[] { 1, 2, 3 };

                void M()
                {
                    Parallel.ForEach(Partitioner.Create(0L, items.LongLength), (range, state) =>
                    {
                        for (long index = range.Item1; index < range.Item2; index++)
                        {
                            Work(index, state);
                        }
                    });
                }

                void Work(long index, ParallelLoopState state)
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_CallAfterABlankLine_KeepsTheBlankLine()
    {
        return CodeFixTestRunner.RunAsync<ParallelForPerItemBodyAnalyzer, ParallelForPerItemBodyCodeFixProvider>(
            """
            using System.Threading.Tasks;
            class C
            {
                int total;
                int[] items = new int[] { 1, 2, 3 };

                void M()
                {
                    total = 1;

                    {|E128233:Parallel.For(0, items.Length, i => total += items[i])|};
                }
            }
            """,
            """
            using System.Collections.Concurrent;
            using System.Threading.Tasks;
            class C
            {
                int total;
                int[] items = new int[] { 1, 2, 3 };

                void M()
                {
                    total = 1;

                    Parallel.ForEach(Partitioner.Create(0, items.Length), range =>
                    {
                        for (int i = range.Item1; i < range.Item2; i++)
                        {
                            total += items[i];
                        }
                    });
                }
            }
            """);
    }
}
