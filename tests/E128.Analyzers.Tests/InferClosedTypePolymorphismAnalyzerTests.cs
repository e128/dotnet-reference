using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class InferClosedTypePolymorphismAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<InferClosedTypePolymorphismAnalyzer>(
            "using System.Text.Json;\n\n" + code,
            null,
            new AnalyzerTestOptions
            {
                LanguageVersion = LanguageVersion.Preview,
                Sources = [UnionTestRuntime.StubSource],
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ReportsClosedTypeSerializedWithoutOptions()
    {
        return VerifyAsync("""
                           public closed class Pet
                           {
                               public string Name { get; set; } = "";
                           }

                           internal sealed class Dog : Pet
                           {
                           }

                           class C
                           {
                               string M(Pet pet)
                               {
                                   return {|E128419:JsonSerializer.Serialize(pet)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ReportsClosedTypeSerializedWithOptionsVariable()
    {
        return VerifyAsync("""
                           public closed class Pet
                           {
                               public string Name { get; set; } = "";
                           }

                           class C
                           {
                               string M(Pet pet, JsonSerializerOptions options)
                               {
                                   return {|E128419:JsonSerializer.Serialize(pet, options)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SkipsOpenTypeSerializedWithoutOptions()
    {
        return VerifyAsync("""
                           public class Pet
                           {
                               public string Name { get; set; } = "";
                           }

                           class C
                           {
                               string M(Pet pet)
                               {
                                   return JsonSerializer.Serialize(pet);
                               }
                           }
                           """);
    }
}
