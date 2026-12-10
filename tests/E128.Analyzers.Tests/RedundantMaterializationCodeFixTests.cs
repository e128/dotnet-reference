using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class RedundantMaterializationCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<
            RedundantMaterializationAnalyzer,
            RedundantMaterializationCodeFixProvider>(
            source,
            fixedCode,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_RemovesToList()
    {
        return VerifyFixAsync(
            """
            using System.Collections.Generic;
            using System.Linq;

            class C
            {
                List<int> M(List<int> values)
                {
                    return {|E128342:values.ToList()|};
                }
            }
            """,
            """
            using System.Collections.Generic;
            using System.Linq;

            class C
            {
                List<int> M(List<int> values)
                {
                    return values;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheReceiverIsAConditionalExpression()
    {
        return CodeFixTestRunner.NoFixAsync<
            RedundantMaterializationAnalyzer,
            RedundantMaterializationCodeFixProvider>(
            """
            using System.Collections.Generic;
            using System.Linq;

            class C
            {
                List<int> M(bool flag, List<int> first, List<int> second)
                {
                    return {|E128342:(flag ? first : second).ToList()|};
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_RemovesToArray()
    {
        return VerifyFixAsync(
            """
            using System.Linq;

            class C
            {
                int[] M(int[] values)
                {
                    return {|E128342:values.ToArray()|};
                }
            }
            """,
            """
            using System.Linq;

            class C
            {
                int[] M(int[] values)
                {
                    return values;
                }
            }
            """);
    }
}
