using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class LargeStructByValueFixExtraBranchTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenNestedArrayElementIsPreDecremented()
    {
        return CodeFixTestRunner.NoFixAsync<LargeStructByValueAnalyzer, LargeStructByValueCodeFixProvider>(
            """
            readonly struct Big
            {
                public readonly int[] Items;
                public readonly long A;
                public readonly long B;
                public Big(int[] items) { Items = items; A = 0; B = 0; }
            }

            class C
            {
                static int Use({|E128217:Big value|}) => --value.Items[0];
            }
            """,
            CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_WhenNestedArrayElementIsNegated()
    {
        return CodeFixTestRunner.RunAsync<LargeStructByValueAnalyzer, LargeStructByValueCodeFixProvider>(
            """
            readonly struct Big
            {
                public readonly int[] Items;
                public readonly long A;
                public readonly long B;
                public Big(int[] items) { Items = items; A = 0; B = 0; }
            }

            class C
            {
                static int Use({|E128217:Big value|}) => -value.Items[0];
            }
            """,
            """
            readonly struct Big
            {
                public readonly int[] Items;
                public readonly long A;
                public readonly long B;
                public Big(int[] items) { Items = items; A = 0; B = 0; }
            }

            class C
            {
                static int Use(in Big value) => -value.Items[0];
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }
}
