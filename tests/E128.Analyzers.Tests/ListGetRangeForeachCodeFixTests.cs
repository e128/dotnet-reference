using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ListGetRangeForeachCodeFixTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReplacesTheForeachWithAsSpan()
    {
        return CodeFixTestRunner.RunAsync<ListGetRangeAnalyzer, ListGetRangeCodeFixProvider>(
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
            """
            using System.Collections.Generic;
            using System.Runtime.InteropServices;

            class C
            {
                int Sum(List<int> items)
                {
                    int total = 0;
                    foreach (var item in CollectionsMarshal.AsSpan(items))
                    {
                        total += item;
                    }
                    return total;
                }
            }
            """,
            expected: [new DiagnosticResult("E128084", DiagnosticSeverity.Warning).WithLocation(0)],
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_KeepsExistingInteropUsing()
    {
        return CodeFixTestRunner.RunAsync<ListGetRangeAnalyzer, ListGetRangeCodeFixProvider>(
            """
            using System.Collections.Generic;
            using System.Runtime.InteropServices;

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
            """
            using System.Collections.Generic;
            using System.Runtime.InteropServices;

            class C
            {
                int Sum(List<int> items)
                {
                    int total = 0;
                    foreach (var item in CollectionsMarshal.AsSpan(items))
                    {
                        total += item;
                    }
                    return total;
                }
            }
            """,
            expected: [new DiagnosticResult("E128084", DiagnosticSeverity.Warning).WithLocation(0)],
            options: CodeFixTestRunner.StrictWarnings);
    }
}
