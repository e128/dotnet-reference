using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class Utf8JsonRoundTripAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task GenericSerialize_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<Utf8JsonRoundTripAnalyzer>("""
                           using System.Text;
                           using System.Text.Json;

                           class C
                           {
                               static byte[] M(object value)
                               {
                                   return {|E128462:Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value))|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TypeOverloadWithOptions_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<Utf8JsonRoundTripAnalyzer>("""
                           using System.Text;
                           using System.Text.Json;

                           class C
                           {
                               static byte[] M(object value, JsonSerializerOptions options)
                               {
                                   return {|E128462:System.Text.Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value, typeof(object), options))|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task OtherEncoding_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<Utf8JsonRoundTripAnalyzer>("""
                           using System.Text;
                           using System.Text.Json;

                           class C
                           {
                               static byte[] M(object value)
                               {
                                   return Encoding.Unicode.GetBytes(JsonSerializer.Serialize(value));
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Utf8EncodingInstance_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<Utf8JsonRoundTripAnalyzer>("""
                           using System.Text;
                           using System.Text.Json;

                           class C
                           {
                               static byte[] M(object value, UTF8Encoding encoding)
                               {
                                   return encoding.GetBytes(JsonSerializer.Serialize(value));
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task JsonHeldInLocal_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<Utf8JsonRoundTripAnalyzer>("""
                           using System.Text;
                           using System.Text.Json;

                           class C
                           {
                               static byte[] M(object value)
                               {
                                   var json = JsonSerializer.Serialize(value);
                                   return Encoding.UTF8.GetBytes(json);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task OtherStringArgument_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<Utf8JsonRoundTripAnalyzer>("""
                           using System.Text;

                           class C
                           {
                               static byte[] M(object value)
                               {
                                   return Encoding.UTF8.GetBytes(value.ToString() ?? string.Empty);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CharArrayOverload_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<Utf8JsonRoundTripAnalyzer>("""
                           using System.Text;
                           using System.Text.Json;

                           class C
                           {
                               static byte[] M(object value)
                               {
                                   return Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value).ToCharArray());
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UserSerializer_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<Utf8JsonRoundTripAnalyzer>("""
                           using System.Text;

                           static class JsonSerializer
                           {
                               internal static string Serialize(object value)
                               {
                                   return string.Empty;
                               }

                               internal static byte[] SerializeToUtf8Bytes(object value)
                               {
                                   return [];
                               }
                           }

                           class C
                           {
                               static byte[] M(object value)
                               {
                                   return Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value));
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task DeserializeDirection_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<Utf8JsonRoundTripAnalyzer>("""
                           using System.Text;
                           using System.Text.Json;

                           class C
                           {
                               static int M(byte[] bytes)
                               {
                                   return JsonSerializer.Deserialize<int>(Encoding.UTF8.GetString(bytes));
                               }
                           }
                           """);
    }
}
