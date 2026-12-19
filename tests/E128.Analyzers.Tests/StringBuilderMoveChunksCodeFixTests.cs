using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class StringBuilderMoveChunksCodeFixTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenMoveChunksIsNotInTheReferenceAssemblies()
    {
        return CodeFixTestRunner.NoFixAsync<StringBuilderMoveChunksAnalyzer, StringBuilderMoveChunksCodeFixProvider>(
            """
            using System.Text;
            class C
            {
                StringBuilder M(StringBuilder source)
                {
                    {|E128415:var snapshot = new StringBuilder(source.ToString());|}
                    source.Clear();
                    return snapshot;
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }
}
