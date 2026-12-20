using System;
using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class RequiredJsonConstructorParameterBranchCoverageTests
{
    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_NullContext_Throws()
    {
        var analyzer = new RequiredJsonConstructorParameterAnalyzer();

        _ = Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NamedOptionsArgumentAndWrappedCollectionTypes_Fire()
    {
        return AnalyzerTestRunner.VerifyAsync<RequiredJsonConstructorParameterAnalyzer>("""
            #nullable enable
            using System.Collections.Generic;
            using System.Text.Json;

            class C
            {
                internal static List<Payload>? Named(string json)
                {
                    return JsonSerializer.Deserialize<List<Payload>>(
                        options: (JsonSerializerOptions)(new JsonSerializerOptions { RespectRequiredConstructorParameters = true }),
                        json: json);
                }

                internal static Dictionary<string, Other[]>? Nested(string json)
                {
                    return JsonSerializer.Deserialize<Dictionary<string, Other[]>>(
                        json,
                        new JsonSerializerOptions { WriteIndented = true, RespectRequiredConstructorParameters = true });
                }
            }

            public sealed record Payload(string? {|E128412:Note|});

            public sealed record Other(int? {|E128412:Count|});
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task OptionsReachedThroughLocalAliasesAndConstants_Fire()
    {
        return AnalyzerTestRunner.VerifyAsync<RequiredJsonConstructorParameterAnalyzer>("""
            #nullable enable
            using System.Text.Json;

            class C
            {
                private const bool Strict = true;

                internal static Payload? Alias(string json)
                {
                    var a = new JsonSerializerOptions { WriteIndented = true, RespectRequiredConstructorParameters = true };
                    var b = a;
                    var c = (b);
                    return JsonSerializer.Deserialize<Payload>(json, c);
                }

                internal static Other? Constant(string json)
                {
                    return JsonSerializer.Deserialize<Other>(
                        json,
                        new JsonSerializerOptions { RespectRequiredConstructorParameters = Strict });
                }
            }

            public sealed record Payload(string? {|E128412:Note|});

            public sealed record Other(int? {|E128412:Count|});
            """);
    }

    private const string OptionsThatCannotBeProvenEnabled_DoNotFireSource = """
            #nullable enable
            using System;
            using System.Text.Json;
            using System.Text.Json.Serialization.Metadata;

            class C
            {
                private static JsonSerializerOptions Shared => new() { RespectRequiredConstructorParameters = true };

                internal static Payload? FromParameter(string json, JsonSerializerOptions options)
                {
                    return JsonSerializer.Deserialize<Payload>(json, options);
                }

                internal static Payload? FromProperty(string json)
                {
                    return JsonSerializer.Deserialize<Payload>(json, Shared);
                }

                internal static Payload? NullOptions(string json)
                {
                    return JsonSerializer.Deserialize<Payload>(json, (JsonSerializerOptions?)null);
                }

                internal static Payload? NoInitializer(string json)
                {
                    JsonSerializerOptions options;
                    options = new JsonSerializerOptions { RespectRequiredConstructorParameters = true };
                    return JsonSerializer.Deserialize<Payload>(json, options);
                }

                internal static Payload? NonConstantValue(string json, bool flag)
                {
                    return JsonSerializer.Deserialize<Payload>(
                        json,
                        new JsonSerializerOptions { RespectRequiredConstructorParameters = flag });
                }

                internal static Payload? NoInitializerBlock(string json)
                {
                    return JsonSerializer.Deserialize<Payload>(json, new JsonSerializerOptions());
                }

                internal static Payload? WrongType(string json)
                {
                    object boxed = new JsonSerializerOptions { RespectRequiredConstructorParameters = true };
                    return JsonSerializer.Deserialize<Payload>(json, (JsonSerializerOptions)boxed);
                }

                internal static Payload? TypeInfoOverload(string json, JsonTypeInfo<Payload> info)
                {
                    return JsonSerializer.Deserialize(json, info);
                }

                internal static object? NonGeneric(string json)
                {
                    return JsonSerializer.Deserialize(
                        json,
                        typeof(Payload),
                        new JsonSerializerOptions { RespectRequiredConstructorParameters = true });
                }

                internal static Uri? MetadataType(string json)
                {
                    return JsonSerializer.Deserialize<Uri>(
                        json,
                        new JsonSerializerOptions { RespectRequiredConstructorParameters = true });
                }

                internal static string Serialize(Payload payload)
                {
                    return JsonSerializer.Serialize(
                        payload,
                        new JsonSerializerOptions { RespectRequiredConstructorParameters = true });
                }

                internal static Payload? TooDeep(string json)
                {
                    var o0 = new JsonSerializerOptions { RespectRequiredConstructorParameters = true };
                    var o1 = o0;
                    var o2 = o1;
                    var o3 = o2;
                    var o4 = o3;
                    var o5 = o4;
                    var o6 = o5;
                    return JsonSerializer.Deserialize<Payload>(json, o6);
                }
            }

            public sealed record Payload(string? Note);
            """;

    [Fact]
    [Trait("Category", "CI")]
    public Task OptionsThatCannotBeProvenEnabled_DoNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<RequiredJsonConstructorParameterAnalyzer>(OptionsThatCannotBeProvenEnabled_DoNotFireSource);
    }

    private const string ConstructorSelection_ReportsOnlyDeserializationConstructorsSource = """
            #nullable enable
            using System.Text.Json;
            using System.Text.Json.Serialization;

            class C
            {
                private static readonly JsonSerializerOptions Options = new() { RespectRequiredConstructorParameters = true };

                internal static object?[] M(string json)
                {
                    return
                    [
                        JsonSerializer.Deserialize<TwoMarked>(json, Options),
                        JsonSerializer.Deserialize<PrivateMarked>(json, Options),
                        JsonSerializer.Deserialize<Ambiguous>(json, Options),
                        JsonSerializer.Deserialize<Shape>(json, Options),
                        JsonSerializer.Deserialize<Special>(json, Options),
                        JsonSerializer.Deserialize<Box<Plain>>(json, Options),
                        JsonSerializer.Deserialize<MarkedStruct>(json, Options),
                        JsonSerializer.Deserialize<PlainStruct>(json, Options)
                    ];
                }
            }

            public sealed class TwoMarked
            {
                [JsonConstructor]
                public TwoMarked(string? {|E128412:first|}) { }

                [JsonConstructor]
                public TwoMarked(int? {|E128412:second|}, string name) { }
            }

            public sealed class PrivateMarked
            {
                [JsonConstructor]
                private PrivateMarked(string? {|E128412:hidden|}) { }

                public PrivateMarked() { }
            }

            public sealed class Ambiguous
            {
                public Ambiguous(string? one) { }

                public Ambiguous(int? two) { }
            }

            public abstract class Shape
            {
                protected Shape(string? name) { }
            }

            public sealed class Special
            {
                public Special(string? {|E128412:label|}) { }
            }

            public sealed class Plain
            {
                public Plain(string? {|E128412:tag|}) { }
            }

            public sealed class Box<T>
            {
                [JsonConstructor]
                public Box(T? value, string? {|E128412:name|}, params string[]? rest) { }
            }

            public readonly struct MarkedStruct
            {
                [JsonConstructor]
                public MarkedStruct(int? {|E128412:amount|}) { }
            }

            public readonly struct PlainStruct
            {
                public PlainStruct(int? amount) { }
            }
            """;

    [Fact]
    [Trait("Category", "CI")]
    public Task ConstructorSelection_ReportsOnlyDeserializationConstructors()
    {
        return AnalyzerTestRunner.VerifyAsync<RequiredJsonConstructorParameterAnalyzer>(ConstructorSelection_ReportsOnlyDeserializationConstructorsSource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SourceGenerationContexts_OnlyEnabledOptionContributesTypes()
    {
        return AnalyzerTestRunner.VerifyAsync<RequiredJsonConstructorParameterAnalyzer>("""
            #nullable enable
            using System;
            using System.Text.Json;
            using System.Text.Json.Serialization;

            [JsonSerializable(typeof(Payload))]
            [JsonSerializable(typeof(Other[]))]
            [JsonSerializable(typeof(int))]
            [JsonSourceGenerationOptions(WriteIndented = true, RespectRequiredConstructorParameters = true)]
            [Obsolete]
            class EnabledContext
            {
            }

            [JsonSerializable(typeof(Hidden))]
            [JsonSourceGenerationOptions(WriteIndented = true)]
            class IndentedContext
            {
            }

            [JsonSerializable(typeof(Hidden))]
            class PlainContext
            {
            }

            [JsonSerializable(typeof(Hidden))]
            [JsonSourceGenerationOptions(RespectRequiredConstructorParameters = false)]
            class DisabledContext
            {
            }

            class C
            {
                internal static Payload? Again(string json)
                {
                    return JsonSerializer.Deserialize<Payload>(
                        json,
                        new JsonSerializerOptions { RespectRequiredConstructorParameters = true });
                }
            }

            public sealed record Payload(string? {|E128412:Note|});

            public sealed record Other(int? {|E128412:Count|});

            public sealed record Hidden(string? Secret);
            """);
    }
}
