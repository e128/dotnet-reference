using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class Utf8JsonRoundTripCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<Utf8JsonRoundTripAnalyzer, Utf8JsonRoundTripCodeFixProvider>(
            source,
            fixedCode,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenReplacementBindsToALocalFunction()
    {
        return CodeFixTestRunner.NoFixAsync<Utf8JsonRoundTripAnalyzer, Utf8JsonRoundTripCodeFixProvider>(
            """
            using System.Text;
            using static System.Text.Json.JsonSerializer;

            class C
            {
                static byte[] M(int value)
                {
                    static byte[] SerializeToUtf8Bytes(int _) => [];
                    _ = SerializeToUtf8Bytes(value);
                    return {|E128462:Encoding.UTF8.GetBytes(Serialize(value))|};
                }
            }
            """,
            CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenReplacementBindingIsAmbiguous()
    {
        return CodeFixTestRunner.NoFixAsync<Utf8JsonRoundTripAnalyzer, Utf8JsonRoundTripCodeFixProvider>(
            """
            using System.Text;
            using System.Text.Json;
            using static AlternateSerializer;
            using static System.Text.Json.JsonSerializer;

            static class AlternateSerializer
            {
                public static byte[] SerializeToUtf8Bytes<T>(T value, JsonSerializerOptions options) => [];
            }

            class C
            {
                static byte[] M(int value, JsonSerializerOptions options) =>
                    {|E128462:Encoding.UTF8.GetBytes(Serialize(value, options))|};
            }
            """,
            CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheWrapperContainsDirectives()
    {
        return CodeFixTestRunner.NoFixAsync<Utf8JsonRoundTripAnalyzer, Utf8JsonRoundTripCodeFixProvider>(
            """
            using System.Text;
            using System.Text.Json;
            class C
            {
                static byte[] M(int value) => {|E128462:Encoding.UTF8.GetBytes(
            #if NEVER
                    JsonSerializer.Serialize(0)
            #else
                    JsonSerializer.Serialize(value)
            #endif
                    )|};
            }
            """,
            CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_KeepsTypeArgumentsAndOptions()
    {
        return VerifyFixAsync(
            """
            using System.Text;
            using System.Text.Json;

            class Payload
            {
            }

            class C
            {
                static byte[] M(Payload value, JsonSerializerOptions options)
                {
                    return {|E128462:Encoding.UTF8.GetBytes(JsonSerializer.Serialize<Payload>(value, options))|};
                }
            }
            """,
            """
            using System.Text;
            using System.Text.Json;

            class Payload
            {
            }

            class C
            {
                static byte[] M(Payload value, JsonSerializerOptions options)
                {
                    return JsonSerializer.SerializeToUtf8Bytes<Payload>(value, options);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_RewritesTypeOverload()
    {
        return VerifyFixAsync(
            """
            using System.Text;
            using System.Text.Json;

            class C
            {
                static byte[] M(object value)
                {
                    var bytes = {|E128462:Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value, typeof(object)))|};
                    return bytes;
                }
            }
            """,
            """
            using System.Text;
            using System.Text.Json;

            class C
            {
                static byte[] M(object value)
                {
                    var bytes = JsonSerializer.SerializeToUtf8Bytes(value, typeof(object));
                    return bytes;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_RewritesUsingStaticCall()
    {
        return VerifyFixAsync(
            """
            using System.Text;
            using static System.Text.Json.JsonSerializer;

            class C
            {
                static byte[] M(object value)
                {
                    return {|E128462:Encoding.UTF8.GetBytes(Serialize(value))|};
                }
            }
            """,
            """
            using System.Text;
            using static System.Text.Json.JsonSerializer;

            class C
            {
                static byte[] M(object value)
                {
                    return SerializeToUtf8Bytes(value);
                }
            }
            """);
    }
}
