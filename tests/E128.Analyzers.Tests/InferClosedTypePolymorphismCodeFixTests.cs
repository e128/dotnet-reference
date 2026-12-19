using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class InferClosedTypePolymorphismCodeFixTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenThePropertyIsNotInTheReferenceAssemblies()
    {
        return CodeFixTestRunner.NoFixAsync<InferClosedTypePolymorphismAnalyzer, InferClosedTypePolymorphismCodeFixProvider>(
            """
            using System.Text.Json;
            internal closed class Pet
            {
                public string Name { get; set; } = "";
            }
            class C
            {
                string M(Pet pet)
                {
                    return {|E128419:JsonSerializer.Serialize(pet)|};
                }
            }
            """,
            CodeFixTestRunner.StrictWarnings with { Sources = [UnionTestRuntime.StubSource] });
    }
}
