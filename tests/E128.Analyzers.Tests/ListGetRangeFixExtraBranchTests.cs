using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ListGetRangeFixExtraBranchTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_GetRangeKeepsExistingInteropUsing()
    {
        return CodeFixTestRunner.RunAsync<ListGetRangeAnalyzer, ListGetRangeCodeFixProvider>(
            """
            #nullable enable
            using System.Collections.Generic;
            using System.Runtime.InteropServices;

            class C
            {
                IReadOnlyList<int> Slice(List<int> items, int start, int count)
                    => {|E128084:items.GetRange(start, count)|};
            }
            """,
            """
            #nullable enable
            using System.Collections.Generic;
            using System.Runtime.InteropServices;

            class C
            {
                IReadOnlyList<int> Slice(List<int> items, int start, int count)
                    => CollectionsMarshal.AsSpan(items).Slice(start, count).ToArray();
            }
            """,
            markupOptions: MarkupOptions.UseFirstDescriptor,
            options: CodeFixTestRunner.StrictWarnings);
    }
}
