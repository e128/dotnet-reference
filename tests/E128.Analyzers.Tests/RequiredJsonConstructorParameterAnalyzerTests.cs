using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class RequiredJsonConstructorParameterAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task SourceGenerated_NullableReferenceParameterWithoutDefault_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<RequiredJsonConstructorParameterAnalyzer>("""
            #nullable enable
            using System.Text.Json.Serialization;

            [JsonSourceGenerationOptions(RespectRequiredConstructorParameters = true)]
            [JsonSerializable(typeof(Payload))]
            class Context
            {
            }

            public sealed record Payload(string? {|E128412:Note|});
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SourceGenerated_NullableValueTypeParameterWithoutDefault_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<RequiredJsonConstructorParameterAnalyzer>("""
            #nullable enable
            using System.Text.Json.Serialization;

            [JsonSourceGenerationOptions(RespectRequiredConstructorParameters = true)]
            [JsonSerializable(typeof(Payload))]
            class Context
            {
            }

            public sealed record Payload(int? {|E128412:Count|});
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RuntimeInlineOptionsTrue_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<RequiredJsonConstructorParameterAnalyzer>("""
            #nullable enable
            using System.Text.Json;

            class C
            {
                internal static Payload? M(string json)
                {
                    return JsonSerializer.Deserialize<Payload>(
                        json,
                        new JsonSerializerOptions { RespectRequiredConstructorParameters = true });
                }
            }

            public sealed record Payload(string? {|E128412:Note|});
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RuntimeOptionsFieldTrue_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<RequiredJsonConstructorParameterAnalyzer>("""
            #nullable enable
            using System.Text.Json;

            class C
            {
                private static readonly JsonSerializerOptions Options = new()
                {
                    RespectRequiredConstructorParameters = true
                };

                internal static Payload? M(string json) => JsonSerializer.Deserialize<Payload>(json, Options);
            }

            public sealed record Payload(string? {|E128412:Note|});
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RuntimeNamedJsonArgumentWithPositionalOptions_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<RequiredJsonConstructorParameterAnalyzer>("""
            #nullable enable
            using System.Text.Json;

            class C
            {
                internal static Payload? M(string json)
                {
                    return JsonSerializer.Deserialize<Payload>(
                        json: json,
                        new JsonSerializerOptions { RespectRequiredConstructorParameters = true });
                }
            }

            public sealed record Payload(string? {|E128412:Note|});
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CrossFileOptionsField_DoesNotThrowAndDoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<RequiredJsonConstructorParameterAnalyzer>(
            """
            #nullable enable
            using System.Text.Json;

            class C
            {
                internal static Payload? M(string json) => JsonSerializer.Deserialize<Payload>(json, Shared.Options);
            }

            public sealed record Payload(string? Note);
            """,
            null,
            new AnalyzerTestOptions { Sources = [CrossFileOptionsSource] });
    }

    private const string CrossFileOptionsSource = """
        #nullable enable
        using System.Text.Json;

        public static class Shared
        {
            public static readonly JsonSerializerOptions Options = new()
            {
                RespectRequiredConstructorParameters = true
            };
        }
        """;

    [Fact]
    [Trait("Category", "CI")]
    public Task JsonConstructorMarkedParameter_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<RequiredJsonConstructorParameterAnalyzer>("""
            #nullable enable
            using System.Text.Json;
            using System.Text.Json.Serialization;

            class C
            {
                internal static Payload? M(string json)
                {
                    return JsonSerializer.Deserialize<Payload>(
                        json,
                        new JsonSerializerOptions { RespectRequiredConstructorParameters = true });
                }
            }

            public sealed class Payload
            {
                public Payload()
                {
                }

                [JsonConstructor]
                public Payload(string? {|E128412:note|})
                {
                    Note = note;
                }

                public string? Note { get; }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task DefaultedNullableParameter_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<RequiredJsonConstructorParameterAnalyzer>("""
            #nullable enable
            using System.Text.Json.Serialization;

            [JsonSourceGenerationOptions(RespectRequiredConstructorParameters = true)]
            [JsonSerializable(typeof(Payload))]
            class Context
            {
            }

            public sealed record Payload(string? Note = null);
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NonNullableParameter_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<RequiredJsonConstructorParameterAnalyzer>("""
            #nullable enable
            using System.Text.Json.Serialization;

            [JsonSourceGenerationOptions(RespectRequiredConstructorParameters = true)]
            [JsonSerializable(typeof(Payload))]
            class Context
            {
            }

            public sealed record Payload(string Note);
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SourceGeneratedOptionFalse_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<RequiredJsonConstructorParameterAnalyzer>("""
            #nullable enable
            using System.Text.Json.Serialization;

            [JsonSourceGenerationOptions(RespectRequiredConstructorParameters = false)]
            [JsonSerializable(typeof(Payload))]
            class Context
            {
            }

            public sealed record Payload(string? Note);
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RuntimeOptionsFalse_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<RequiredJsonConstructorParameterAnalyzer>("""
            #nullable enable
            using System.Text.Json;

            class C
            {
                internal static Payload? M(string json)
                {
                    return JsonSerializer.Deserialize<Payload>(
                        json,
                        new JsonSerializerOptions { RespectRequiredConstructorParameters = false });
                }
            }

            public sealed record Payload(string? Note);
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UnreferencedType_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<RequiredJsonConstructorParameterAnalyzer>("""
            #nullable enable
            public sealed record Payload(string? Note);
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ParameterlessAndParameterizedConstructors_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<RequiredJsonConstructorParameterAnalyzer>("""
            #nullable enable
            using System.Text.Json;
            using System.Text.Json.Serialization;

            class C
            {
                internal static Payload? M(string json)
                {
                    return JsonSerializer.Deserialize<Payload>(
                        json,
                        new JsonSerializerOptions { RespectRequiredConstructorParameters = true });
                }
            }

            public sealed class Payload
            {
                public Payload()
                {
                }

                public Payload(string? note)
                {
                    Note = note;
                }

                public string? Note { get; }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RuntimeOtherOptionsInstance_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<RequiredJsonConstructorParameterAnalyzer>("""
            #nullable enable
            using System.Text.Json;

            class C
            {
                internal static Payload? M(string json)
                {
                    var enabled = new JsonSerializerOptions { RespectRequiredConstructorParameters = true };
                    var used = new JsonSerializerOptions();
                    return JsonSerializer.Deserialize<Payload>(json, used);
                }
            }

            public sealed record Payload(string? Note);
            """);
    }
}
