using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class CollectionLoopBranchCoverageTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task ListForLoop_StaysSilent_WhenTheIndexerIsIncremented()
    {
        return AnalyzerTestRunner.VerifyAsync<ListGetRangeAnalyzer>(
            """
            using System.Collections.Generic;

            class C
            {
                void M(List<int> items)
                {
                    for (int i = 0; i < items.Count; i++)
                    {
                        items[i]++;
                    }
                }
            }
            """,
            options: new AnalyzerTestOptions { CompilerDiagnostics = CompilerDiagnostics.Warnings });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ListForLoop_StaysSilent_WhenTheLoopDoesNotReadAnElement()
    {
        return AnalyzerTestRunner.VerifyAsync<ListGetRangeAnalyzer>(
            """
            using System.Collections.Generic;

            class C
            {
                int M(List<int> items)
                {
                    int count = 0;
                    for (int i = 0; i < items.Count; i++)
                    {
                        count++;
                    }
                    return count;
                }
            }
            """,
            options: new AnalyzerTestOptions { CompilerDiagnostics = CompilerDiagnostics.Warnings });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ListForeach_ReportsAndFixes_AThisQualifiedField()
    {
        return CodeFixTestRunner.RunAsync<ListGetRangeAnalyzer, ListGetRangeCodeFixProvider>(
            """
            using System.Collections.Generic;
            using System.Runtime.InteropServices;

            class C
            {
                private readonly List<int> items = new();

                int M()
                {
                    int total = 0;
                    {|E128084:foreach (var item in this.items)
                    {
                        total += item;
                    }|}
                    return total;
                }
            }
            """,
            """
            using System.Collections.Generic;
            using System.Runtime.InteropServices;

            class C
            {
                private readonly List<int> items = new();

                int M()
                {
                    int total = 0;
                    foreach (var item in CollectionsMarshal.AsSpan(this.items))
                    {
                        total += item;
                    }
                    return total;
                }
            }
            """,
            markupOptions: MarkupOptions.UseFirstDescriptor,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ListForeach_StaysSilent_WhenTheReceiverIsAProperty()
    {
        return AnalyzerTestRunner.VerifyAsync<ListGetRangeAnalyzer>(
            """
            using System.Collections.Generic;

            class C
            {
                List<int> Items { get; } = new();

                int M()
                {
                    int total = 0;
                    foreach (var item in this.Items)
                    {
                        total += item;
                    }
                    return total;
                }
            }
            """,
            options: new AnalyzerTestOptions { CompilerDiagnostics = CompilerDiagnostics.Warnings });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task GetRange_PreservesEvaluationOrder_WhenArgumentsAreReordered()
    {
        return CodeFixTestRunner.RunAsync<ListGetRangeAnalyzer, ListGetRangeCodeFixProvider>(
            """
            #nullable enable
            using System.Collections.Generic;
            using System.Runtime.InteropServices;

            class C
            {
                IReadOnlyList<int> M(List<int> items)
                {
                    return {|E128084:items.GetRange(count: 2, index: 1)|};
                }
            }
            """,
            """
            #nullable enable
            using System.Collections.Generic;
            using System.Runtime.InteropServices;

            class C
            {
                IReadOnlyList<int> M(List<int> items)
                {
                    return CollectionsMarshal.AsSpan(items).Slice(length: 2, start: 1).ToArray();
                }
            }
            """,
            markupOptions: MarkupOptions.UseFirstDescriptor,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SortHoist_OffersNoFix_WhenTheLoopIsAnUnbracedIfBody()
    {
        return CodeFixTestRunner.NoFixAsync<SortInLoopAnalyzer, SortHoistCodeFixProvider>(
            """
            using System.Collections.Generic;

            class C
            {
                void M(List<int> items, bool enabled, int count)
                {
                    if (enabled)
                        for (int i = 0; i < count; i++)
                        {
                            {|E128068:items.Sort()|};
                        }
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Theory]
    [InlineData("++items[0]")]
    [InlineData("--items[0]")]
    [InlineData("items[0]++")]
    [InlineData("items[0]--")]
    [Trait("Category", "CI")]
    public Task SortHoist_OffersNoFix_WhenTheLoopChangesAnElement(string mutation)
    {
        return CodeFixTestRunner.NoFixAsync<SortInLoopAnalyzer, SortHoistCodeFixProvider>(
            $$"""
            using System;

            class C
            {
                void M(int[] items, int count)
                {
                    for (int i = 0; i < count; i++)
                    {
                        {|E128068:Array.Sort(items)|};
                        {{mutation}};
                    }
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SortHoist_MovesSort_WhenAnElementIsReadThroughAUnaryExpression()
    {
        return CodeFixTestRunner.RunAsync<SortInLoopAnalyzer, SortHoistCodeFixProvider>(
            """
            using System;

            class C
            {
                void M(int[] items, int count)
                {
                    for (int i = 0; i < count; i++)
                    {
                        {|E128068:Array.Sort(items)|};
                        _ = ~items[0];
                    }
                }
            }
            """,
            """
            using System;

            class C
            {
                void M(int[] items, int count)
                {
                    Array.Sort(items);
                    for (int i = 0; i < count; i++)
                    {
                        _ = ~items[0];
                    }
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task GetOrAdd_RewritesRepeatedReferencesToAnEscapedCapture()
    {
        return CodeFixTestRunner.RunAsync<ConcurrentDictionaryGetOrAddClosureAnalyzer, ConcurrentDictionaryGetOrAddClosureCodeFixProvider>(
            """
            using System.Collections.Concurrent;

            class C
            {
                int M(ConcurrentDictionary<int, int> cache, int key, int @class)
                {
                    return {|E128408:cache.GetOrAdd(key, k => k + @class + @class)|};
                }
            }
            """,
            """
            using System.Collections.Concurrent;

            class C
            {
                int M(ConcurrentDictionary<int, int> cache, int key, int @class)
                {
                    return cache.GetOrAdd(key, static (k, arg) => k + arg + arg, @class);
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SplitEnumeration_RewritesAnIndexedRead()
    {
        return CodeFixTestRunner.RunAsync<SplitEnumerationAnalyzer, SplitEnumerationCodeFixProvider>(
            """
            using System;

            class C
            {
                int M(string line)
                {
                    int count = 0;
                    {|E128231:foreach (var part in line.Split(','))
                    {
                        if (part.Length > 0 && part[0] == 'x')
                        {
                            count++;
                        }
                    }|}
                    return count;
                }
            }
            """,
            """
            using System;

            class C
            {
                int M(string line)
                {
                    int count = 0;
                    foreach (var part in line.AsSpan().Split(','))
                    {
                        if (line.AsSpan()[part].Length > 0 && line.AsSpan()[part][0] == 'x')
                        {
                            count++;
                        }
                    }
                    return count;
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SplitEnumeration_OffersNoFix_WhenThePartIsSliced()
    {
        return CodeFixTestRunner.NoFixAsync<SplitEnumerationAnalyzer, SplitEnumerationCodeFixProvider>(
            """
            class C
            {
                int M(string line)
                {
                    int count = 0;
                    {|E128231:foreach (var part in line.Split(','))
                    {
                        count += part[1..].Length;
                    }|}
                    return count;
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SplitEnumeration_OffersNoFix_WhenComparedWithAVariable()
    {
        return CodeFixTestRunner.NoFixAsync<SplitEnumerationAnalyzer, SplitEnumerationCodeFixProvider>(
            """
            class C
            {
                int M(string line, string marker)
                {
                    int count = 0;
                    {|E128231:foreach (var part in line.Split(','))
                    {
                        if (part == marker)
                        {
                            count++;
                        }
                    }|}
                    return count;
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }
}
