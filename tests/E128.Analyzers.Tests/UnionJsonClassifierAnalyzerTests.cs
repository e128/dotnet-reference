using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class UnionJsonClassifierAnalyzerTests
{
    private const string JsonStubSource =
        """
        namespace System.Text.Json.Serialization
        {
            [global::System.AttributeUsage(
                global::System.AttributeTargets.Class | global::System.AttributeTargets.Struct,
                AllowMultiple = false)]
            public sealed class JsonUnionAttribute : global::System.Attribute
            {
                public global::System.Type? TypeClassifier { get; set; }
            }
        }
        """;

    private static Task VerifyAsync(string code, DiagnosticResult[]? expected = null)
    {
        return AnalyzerTestRunner.VerifyAsync<UnionJsonClassifierAnalyzer>(
            code,
            expected,
            new AnalyzerTestOptions
            {
                LanguageVersion = LanguageVersion.Preview,
                Sources = [UnionTestRuntime.StubSource, JsonStubSource],
                SuppressedDiagnosticIds = ["RSEXPERIMENTAL006"],
            });
    }

    private const string CasesSource =
        """
        using System.Text.Json;
        using System.Text.Json.Serialization;

        internal sealed record Cat(string Name);
        internal sealed record Dog(string Name);
        """;

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTwoObjectCasesReachSerialize()
    {
        return VerifyAsync(
            CasesSource + """

            union {|E128437:Pet|}(Cat, Dog);

            internal static class Store
            {
                internal static string Save(Pet pet) => JsonSerializer.Serialize(pet);
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTwoObjectCasesReachDeserializeWithTypeof()
    {
        return VerifyAsync(
            CasesSource + """

            union {|E128437:Pet|}(Cat, Dog);

            internal static class Store
            {
                internal static object Load() => JsonSerializer.Deserialize("{}", typeof(Pet));
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSerializerUsesAListOfTheUnion()
    {
        return VerifyAsync(
            """
            using System.Collections.Generic;
            using System.Text.Json;
            using System.Text.Json.Serialization;

            internal sealed record Cat(string Name);
            internal sealed record Dog(string Name);

            union {|E128437:Pet|}(Cat, Dog);

            internal static class Store
            {
                internal static string Save(List<Pet> pets) => JsonSerializer.Serialize(pets);
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheUnionHasATypeClassifier()
    {
        return VerifyAsync(
            CasesSource + """

            [JsonUnion(TypeClassifier = typeof(object))]
            union Pet(Cat, Dog);

            internal static class Store
            {
                internal static string Save(Pet pet) => JsonSerializer.Serialize(pet);
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheUnionAttributeHasNoTypeClassifier()
    {
        return VerifyAsync(
            CasesSource + """

            [JsonUnion]
            union {|E128437:Pet|}(Cat, Dog);

            internal static class Store
            {
                internal static string Save(Pet pet) => JsonSerializer.Serialize(pet);
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheUnionHasOneObjectCase()
    {
        return VerifyAsync(
            CasesSource + """

            union Pet(Cat, int);

            internal static class Store
            {
                internal static string Save(Pet pet) => JsonSerializer.Serialize(pet);
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheUnionHasOnlyValueCases()
    {
        return VerifyAsync(
            """
            using System.Text.Json;

            union Number(int, bool);

            internal static class Store
            {
                internal static string Save(Number number) => JsonSerializer.Serialize(number);
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenNoSerializerCallUsesTheUnion()
    {
        return VerifyAsync(
            CasesSource + """

            union Pet(Cat, Dog);

            internal static class Store
            {
                internal static string Save(Pet pet) => pet.ToString();
            }
            """);
    }
}
