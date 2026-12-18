using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class RequiredJsonConstructorParameterCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<RequiredJsonConstructorParameterAnalyzer, RequiredJsonConstructorParameterCodeFixProvider>(
            source,
            fixedCode,
            behaviors: CodeFixTestBehaviors.SkipLocalDiagnosticCheck,
            options: CodeFixTestRunner.StrictWarnings with { FixAllIterations = 1 });
    }

    private static Task VerifyNoFixAsync(string source)
    {
        return CodeFixTestRunner.NoFixAsync<RequiredJsonConstructorParameterAnalyzer, RequiredJsonConstructorParameterCodeFixProvider>(
            source,
            behaviors: CodeFixTestBehaviors.SkipLocalDiagnosticCheck);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TrailingNullableParameter_AddsNullDefault()
    {
        return VerifyFixAsync(
            """
            #nullable enable
            using System.Text.Json.Serialization;

            [JsonSourceGenerationOptions(RespectRequiredConstructorParameters = true)]
            [JsonSerializable(typeof(Payload))]
            class Context
            {
            }

            internal sealed record Payload(string Message, string? {|E128412:Note|});
            """,
            """
            #nullable enable
            using System.Text.Json.Serialization;

            [JsonSourceGenerationOptions(RespectRequiredConstructorParameters = true)]
            [JsonSerializable(typeof(Payload))]
            class Context
            {
            }

            internal sealed record Payload(string Message, string? Note = null);
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NullableParameterBeforeDefaultedParameters_AddsNullDefault()
    {
        return VerifyFixAsync(
            """
            #nullable enable
            using System.Text.Json.Serialization;

            [JsonSourceGenerationOptions(RespectRequiredConstructorParameters = true)]
            [JsonSerializable(typeof(Payload))]
            class Context
            {
            }

            internal sealed record Payload(string? {|E128412:Note|}, int Count = 0);
            """,
            """
            #nullable enable
            using System.Text.Json.Serialization;

            [JsonSourceGenerationOptions(RespectRequiredConstructorParameters = true)]
            [JsonSerializable(typeof(Payload))]
            class Context
            {
            }

            internal sealed record Payload(string? Note = null, int Count = 0);
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NullableParameterBeforeRequiredParameter_NoFix()
    {
        return VerifyNoFixAsync("""
            #nullable enable
            using System.Text.Json.Serialization;

            [JsonSourceGenerationOptions(RespectRequiredConstructorParameters = true)]
            [JsonSerializable(typeof(Payload))]
            class Context
            {
            }

            internal sealed record Payload(string? {|E128412:Note|}, int Count);
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ConstructorTrailingParameter_AddsNullDefault()
    {
        return VerifyFixAsync(
            """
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

            internal sealed class Payload
            {
                [JsonConstructor]
                public Payload(string? {|E128412:note|})
                {
                    Note = note;
                }

                public string? Note { get; }
            }
            """,
            """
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

            internal sealed class Payload
            {
                [JsonConstructor]
                public Payload(string? note = null)
                {
                    Note = note;
                }

                public string? Note { get; }
            }
            """);
    }
}
