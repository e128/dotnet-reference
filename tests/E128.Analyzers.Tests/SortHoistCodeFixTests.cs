using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class SortHoistCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<SortInLoopAnalyzer, SortHoistCodeFixProvider>(
            source,
            fixedCode,
            options: CodeFixTestRunner.StrictWarnings);
    }

    private static Task VerifyNoFixAsync(string code)
    {
        return CodeFixTestRunner.NoFixAsync<SortInLoopAnalyzer, SortHoistCodeFixProvider>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_HoistsTheSortOutOfAForeachLoop()
    {
        return VerifyFixAsync(
            """
            using System.Collections.Generic;

            class C
            {
                void M(List<int> list, List<int> source)
                {
                    foreach (var item in source)
                    {
                        {|E128068:list.Sort()|};
                        _ = item;
                    }
                }
            }
            """,
            """
            using System.Collections.Generic;

            class C
            {
                void M(List<int> list, List<int> source)
                {
                    list.Sort();
                    foreach (var item in source)
                    {
                        _ = item;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_HoistsAnArraySortOutOfAForLoop()
    {
        return VerifyFixAsync(
            """
            using System;

            class C
            {
                void M(int[] items)
                {
                    for (var i = 0; i < items.Length; i++)
                    {
                        {|E128068:Array.Sort(items)|};
                        _ = items[i];
                    }
                }
            }
            """,
            """
            using System;

            class C
            {
                void M(int[] items)
                {
                    Array.Sort(items);
                    for (var i = 0; i < items.Length; i++)
                    {
                        _ = items[i];
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_HoistsASortWithAComparerArgument()
    {
        return VerifyFixAsync(
            """
            using System.Collections.Generic;

            class C
            {
                void M(List<int> list, List<int> source)
                {
                    foreach (var item in source)
                    {
                        {|E128068:list.Sort(Comparer<int>.Default)|};
                        _ = item;
                    }
                }
            }
            """,
            """
            using System.Collections.Generic;

            class C
            {
                void M(List<int> list, List<int> source)
                {
                    list.Sort(Comparer<int>.Default);
                    foreach (var item in source)
                    {
                        _ = item;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheBodyAddsToTheReceiver()
    {
        return VerifyNoFixAsync("""
                                using System.Collections.Generic;

                                class C
                                {
                                    void M(List<int> list, int value)
                                    {
                                        foreach (var item in list)
                                        {
                                            {|E128068:list.Sort()|};
                                            list.Add(value);
                                        }
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheBodyCallsAMethodOnTheReceiver()
    {
        return VerifyNoFixAsync("""
                                using System.Collections.Generic;

                                class C
                                {
                                    void M(List<int> list)
                                    {
                                        foreach (var item in list)
                                        {
                                            {|E128068:list.Sort()|};
                                            _ = list.IndexOf(0);
                                        }
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheBodyPassesTheReceiverAsAnArgument()
    {
        return VerifyNoFixAsync("""
                                using System.Collections.Generic;

                                class C
                                {
                                    void M(List<int> list)
                                    {
                                        foreach (var item in list)
                                        {
                                            {|E128068:list.Sort()|};
                                            Observe(list);
                                        }
                                    }

                                    void Observe(List<int> value)
                                    {
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheReceiverIsAliasedInTheBody()
    {
        return VerifyNoFixAsync("""
                                using System.Collections.Generic;

                                class C
                                {
                                    void M(List<int> list)
                                    {
                                        foreach (var item in list)
                                        {
                                            {|E128068:list.Sort()|};
                                            var other = list;
                                        }
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheSortReadsTheLoopVariable()
    {
        return VerifyNoFixAsync("""
                                using System.Collections.Generic;

                                class C
                                {
                                    void M(List<List<int>> chunks)
                                    {
                                        foreach (var chunk in chunks)
                                        {
                                            {|E128068:chunk.Sort()|};
                                        }
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheSortSitsInsideAnIfStatement()
    {
        return VerifyNoFixAsync("""
                                using System.Collections.Generic;

                                class C
                                {
                                    void M(List<int> list, bool flag)
                                    {
                                        foreach (var item in list)
                                        {
                                            if (flag)
                                            {
                                                {|E128068:list.Sort()|};
                                            }
                                        }
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheSortIsInAnUnbracedBody()
    {
        return VerifyNoFixAsync("""
                                using System.Collections.Generic;

                                class C
                                {
                                    void M(List<int> list, int count)
                                    {
                                        for (var i = 0; i < count; i++)
                                            {|E128068:list.Sort()|};
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheSortIsALinqSort()
    {
        return VerifyNoFixAsync("""
                                using System.Collections.Generic;
                                using System.Linq;

                                class C
                                {
                                    void M(List<int> list)
                                    {
                                        foreach (var item in list)
                                        {
                                            var sorted = {|E128068:list.OrderBy(x => x)|};
                                            _ = sorted;
                                        }
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheReceiverIsAFieldThatAMethodMutates()
    {
        return VerifyNoFixAsync("""
                                using System.Collections.Generic;

                                class C
                                {
                                    private readonly List<int> _items = new();

                                    void Refill()
                                    {
                                        _items.Add(1);
                                    }

                                    void M(int count)
                                    {
                                        for (var i = 0; i < count; i++)
                                        {
                                            Refill();
                                            {|E128068:_items.Sort()|};
                                        }
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheReceiverIsAThisQualifiedField()
    {
        return VerifyNoFixAsync("""
                                using System.Collections.Generic;

                                class C
                                {
                                    private readonly List<int> _items = new();

                                    void M(int count)
                                    {
                                        for (var i = 0; i < count; i++)
                                        {
                                            {|E128068:this._items.Sort()|};
                                        }
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenALambdaCapturesTheLocalReceiver()
    {
        return VerifyNoFixAsync("""
                                using System;
                                using System.Collections.Generic;

                                class C
                                {
                                    void M(int count)
                                    {
                                        var list = new List<int>();
                                        Action refill = () => list.Add(1);
                                        for (var i = 0; i < count; i++)
                                        {
                                            refill();
                                            {|E128068:list.Sort()|};
                                        }
                                    }
                                }
                                """);
    }
}
