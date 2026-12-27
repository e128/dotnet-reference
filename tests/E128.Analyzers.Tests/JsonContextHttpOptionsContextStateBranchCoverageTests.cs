using System;
using System.Linq;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class JsonContextHttpOptionsContextStateBranchCoverageTests
{
    private const string DefaultSerializerDefaults = "public enum JsonSerializerDefaults { General = 0, Web = 1, Other = 2 }";

    private const string DefaultKnownNaming = "public enum JsonKnownNamingPolicy { CamelCase = 1, SnakeCaseLower = 2 }";

    private const string DefaultIgnoreCondition = "public enum JsonIgnoreCondition { Never = 0, WhenWritingNull = 1 }";

    private const string DefaultAttribute = """
        [AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
        public class JsonSourceGenerationOptionsAttribute : Attribute
        {
            public JsonSourceGenerationOptionsAttribute() { }
            public JsonSourceGenerationOptionsAttribute(JsonSerializerDefaults defaults) { }
            public JsonSourceGenerationOptionsAttribute(JsonSerializerDefaults defaults, int extra) { }
            public JsonKnownNamingPolicy PropertyNamingPolicy { get; set; }
            public JsonIgnoreCondition DefaultIgnoreCondition { get; set; }
            public bool RespectNullableAnnotations { get; set; }
            public bool IgnoreReadOnlyFields { get; set; }
            public bool IgnoreReadOnlyProperties { get; set; }
            public bool IncludeFields { get; set; }
        }
        """;

    private const string ObjectAttribute = """
        [AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
        public class JsonSourceGenerationOptionsAttribute : Attribute
        {
            public object? PropertyNamingPolicy { get; set; }
            public object? DefaultIgnoreCondition { get; set; }
            public object? RespectNullableAnnotations { get; set; }
            public object? IgnoreReadOnlyFields { get; set; }
            public object? IgnoreReadOnlyProperties { get; set; }
            public object? IncludeFields { get; set; }
            public object? WriteIndented { get; set; }
        }
        """;

    [Fact]
    [Trait("Category", "CI")]
    public void ReturnsNull_WhenAnEnumValueOrTypeIsMissing()
    {
        Assert.Null(Evaluate(serializerDefaults: "public enum JsonSerializerDefaults { General = 0 }").State);
        Assert.Null(Evaluate(serializerDefaults: "public enum JsonSerializerDefaults { Web = 1 }").State);
        Assert.Null(Evaluate(knownNaming: "public enum JsonKnownNamingPolicy { SnakeCaseLower = 2 }").State);
        Assert.Null(Evaluate(knownNaming: "public enum JsonKnownNamingPolicy { Other = 0 }").State);
        Assert.Null(Evaluate(ignoreCondition: "public enum JsonIgnoreCondition { WhenWritingNull = 1 }").State);
        Assert.Null(Evaluate(ignoreCondition: string.Empty).State);
        Assert.Null(Evaluate(attribute: string.Empty).State);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void ReturnsNull_WhenAnEnumMemberIsNotAConstantField()
    {
        Assert.Null(Evaluate(
            serializerDefaults: "public class JsonSerializerDefaults { public static void Web() { } public static void General() { } }").State);
        Assert.Null(Evaluate(
            serializerDefaults: "public static class JsonSerializerDefaults " +
                                "{ public static readonly object Web = new object(); public static readonly object General = new object(); }").State);
        Assert.Null(Evaluate(
            serializerDefaults: "#nullable enable public static class JsonSerializerDefaults " +
                                "{ public const string? Web = null; public const string? General = null; }").State);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void ReturnsNull_WhenOptionsAttributeIsDuplicated()
    {
        var attribute = DefaultAttribute.Replace(
            "AllowMultiple = false",
            "AllowMultiple = true",
            StringComparison.Ordinal);

        var result = Evaluate(
            declaration: "[JsonSourceGenerationOptions][JsonSourceGenerationOptions] public class AppContext { }",
            attribute: attribute);

        Assert.Null(result.State);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void ReturnsNull_WhenOptionsAttributeArgumentsAreInvalid()
    {
        Assert.Null(Evaluate(
            declaration: "[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, 1)] public class AppContext { }").State);
        Assert.Null(Evaluate(
            declaration: "[JsonSourceGenerationOptions((JsonSerializerDefaults)2)] public class AppContext { }").State);

        var attribute = DefaultAttribute.Replace(
            "public JsonSourceGenerationOptionsAttribute() { }",
            "public JsonSourceGenerationOptionsAttribute() { } " +
            "public JsonSourceGenerationOptionsAttribute(string? value) { }",
            StringComparison.Ordinal);
        Assert.Null(Evaluate(
            declaration: "[JsonSourceGenerationOptions(null)] public class AppContext { }",
            attribute: attribute).State);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void ReturnsNull_WhenNamedArgumentsAreInvalid()
    {
        Assert.Null(Evaluate(
            declaration: "[JsonSourceGenerationOptions(PropertyNamingPolicy = null)] public class AppContext { }",
            attribute: ObjectAttribute).State);
        Assert.Null(Evaluate(
            declaration: "[JsonSourceGenerationOptions(DefaultIgnoreCondition = null)] public class AppContext { }",
            attribute: ObjectAttribute).State);
        Assert.Null(Evaluate(
            declaration: "[JsonSourceGenerationOptions(IncludeFields = 1)] public class AppContext { }",
            attribute: ObjectAttribute).State);
        Assert.Null(Evaluate(
            declaration: "[JsonSourceGenerationOptions(PropertyNamingPolicy = Missing)] public class AppContext { }",
            attribute: ObjectAttribute).State);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void ReturnsState_ForDefaultsAndNamingPolicies()
    {
        var withoutAttribute = Evaluate(declaration: "public class AppContext { }").State;
        Assert.NotNull(withoutAttribute);
        Assert.Equal("PropertyNamingPolicy", Assert.Single(withoutAttribute.Mismatches));

        var web = Evaluate(
            declaration: "[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)] public class AppContext { }").State;
        Assert.NotNull(web);
        Assert.Empty(web.Mismatches);
        Assert.Equal(JsonContextHttpOptionsAnalyzer.ContextDefaults.Web, web.Defaults);
        Assert.False(web.FixableByAddingWebDefaults);

        var general = Evaluate(
            declaration: "[JsonSourceGenerationOptions(JsonSerializerDefaults.General)] public class AppContext { }").State;
        Assert.NotNull(general);
        Assert.Equal("PropertyNamingPolicy", Assert.Single(general.Mismatches));
        Assert.Equal(JsonContextHttpOptionsAnalyzer.ContextDefaults.General, general.Defaults);
        Assert.True(general.FixableByAddingWebDefaults);

        var defaultOptions = Evaluate(declaration: "[JsonSourceGenerationOptions] public class AppContext { }").State;
        Assert.NotNull(defaultOptions);
        Assert.Equal("PropertyNamingPolicy", Assert.Single(defaultOptions.Mismatches));
        Assert.Equal(JsonContextHttpOptionsAnalyzer.ContextDefaults.None, defaultOptions.Defaults);
        Assert.True(defaultOptions.FixableByAddingWebDefaults);

        var explicitCamelCase = Evaluate(
            declaration: "[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)] " +
                         "public class AppContext { }").State;
        Assert.NotNull(explicitCamelCase);
        Assert.Empty(explicitCamelCase.Mismatches);
        Assert.False(explicitCamelCase.FixableByAddingWebDefaults);

        var explicitSnakeCase = Evaluate(
            declaration: "[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)] " +
                         "public class AppContext { }").State;
        Assert.NotNull(explicitSnakeCase);
        Assert.Equal("PropertyNamingPolicy", Assert.Single(explicitSnakeCase.Mismatches));
        Assert.False(explicitSnakeCase.FixableByAddingWebDefaults);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void ReturnsState_WithMismatchesForNamedOptions()
    {
        AssertMismatch(
            "[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, DefaultIgnoreCondition = JsonIgnoreCondition.Never)]",
            "DefaultIgnoreCondition",
            present: false);
        AssertMismatch(
            "[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]",
            "DefaultIgnoreCondition",
            present: true);
        AssertMismatch(
            "[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, RespectNullableAnnotations = true)]",
            "RespectNullableAnnotations",
            present: true);
        AssertMismatch(
            "[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, RespectNullableAnnotations = false)]",
            "RespectNullableAnnotations",
            present: false);
        AssertMismatch(
            "[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, IgnoreReadOnlyFields = true)]",
            "IgnoreReadOnlyFields",
            present: true);
        AssertMismatch(
            "[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, IgnoreReadOnlyFields = false)]",
            "IgnoreReadOnlyFields",
            present: false);
        AssertMismatch(
            "[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, IgnoreReadOnlyProperties = true)]",
            "IgnoreReadOnlyProperties",
            present: true);
        AssertMismatch(
            "[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, IgnoreReadOnlyProperties = false)]",
            "IgnoreReadOnlyProperties",
            present: false);
        AssertMismatch(
            "[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, IncludeFields = true)]",
            "IncludeFields",
            present: true);
        AssertMismatch(
            "[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, IncludeFields = false)]",
            "IncludeFields",
            present: false);
    }

    private static void AssertMismatch(string attribute, string expected, bool present)
    {
        var state = Evaluate(declaration: attribute + " public class AppContext { }").State;
        Assert.NotNull(state);
        Assert.Equal(
            present,
            state.Mismatches.Any(item => string.Equals(item, expected, StringComparison.Ordinal)));
    }

    private static (CSharpCompilation Compilation, JsonContextHttpOptionsAnalyzer.ContextState? State) Evaluate(
        string declaration = "[JsonSourceGenerationOptions] public class AppContext { }",
        string serializerDefaults = DefaultSerializerDefaults,
        string knownNaming = DefaultKnownNaming,
        string ignoreCondition = DefaultIgnoreCondition,
        string attribute = DefaultAttribute)
    {
        var source = $$"""
            #nullable enable
            using System;
            using System.Text.Json;
            using System.Text.Json.Serialization;

            namespace System.Text.Json
            {
                {{serializerDefaults}}
            }

            namespace System.Text.Json.Serialization
            {
                {{knownNaming}}
                {{ignoreCondition}}
                {{attribute}}
            }

            {{declaration}}
            """;
        var tree = CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken);
        var compilation = CSharpCompilation.Create(
            "ContextStateProbe",
            [tree],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)]);
        var context = compilation.GetTypeByMetadataName("AppContext");
        Assert.NotNull(context);
        return (compilation, JsonContextHttpOptionsAnalyzer.TryGetContextState(context, compilation));
    }
}
