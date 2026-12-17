using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ListGetRangeForeachAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenForeachEnumeratesValueTypeList()
    {
        return AnalyzerTestRunner.VerifyAsync<ListGetRangeAnalyzer>(
            """
            using System.Collections.Generic;

            class C
            {
                int Sum(List<int> items)
                {
                    int total = 0;
                    {|#0:foreach (var item in items)
                    {
                        total += item;
                    }|}
                    return total;
                }
            }
            """,
            new DiagnosticResult("E128084", DiagnosticSeverity.Warning).WithLocation(0));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenForeachEnumeratesReferenceTypeList()
    {
        return AnalyzerTestRunner.VerifyAsync<ListGetRangeAnalyzer>("""
            using System.Collections.Generic;

            class C
            {
                int Total(List<string> items)
                {
                    int total = 0;
                    foreach (var item in items)
                    {
                        total += item.Length;
                    }
                    return total;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenForeachBodyMutatesList()
    {
        return AnalyzerTestRunner.VerifyAsync<ListGetRangeAnalyzer>("""
            using System.Collections.Generic;

            class C
            {
                void M(List<int> items)
                {
                    foreach (var item in items)
                    {
                        items.Add(item);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenForeachBodyReadsList()
    {
        return AnalyzerTestRunner.VerifyAsync<ListGetRangeAnalyzer>("""
            using System.Collections.Generic;

            class C
            {
                int M(List<int> items)
                {
                    var count = 0;
                    foreach (var item in items)
                    {
                        count = items.Count;
                    }
                    return count;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenForeachEnumeratesArray()
    {
        return AnalyzerTestRunner.VerifyAsync<ListGetRangeAnalyzer>("""
            class C
            {
                int Sum(int[] items)
                {
                    int total = 0;
                    foreach (var item in items)
                    {
                        total += item;
                    }
                    return total;
                }
            }
            """);
    }
}
