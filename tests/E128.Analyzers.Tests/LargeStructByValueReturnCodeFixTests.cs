using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class LargeStructByValueReturnCodeFixTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_ForLargeStructReturn()
    {
        return CodeFixTestRunner.NoFixAsync<LargeStructByValueAnalyzer, LargeStructByValueCodeFixProvider>(
            """
            class C
            {
                private static decimal _value = 0m;

                static {|E128217:decimal|} M() => _value;
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }
}
