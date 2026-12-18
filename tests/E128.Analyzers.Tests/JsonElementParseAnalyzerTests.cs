using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class JsonElementParseAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<JsonElementParseAnalyzer>("using System.Text.Json;\n\n" + code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task JsonElementParseAnalyzer_ReportsDefaultShapes_SkipsChangingOptionsAndEscapingDocument()
    {
        return VerifyAsync("""
                           class C
                           {
                               JsonElement Serializer(string json)
                               {
                                   return {|E128414:JsonSerializer.Deserialize<JsonElement>(json)|};
                               }

                               JsonElement NamedArgument(string json)
                               {
                                   return {|E128414:JsonSerializer.Deserialize<JsonElement>(json: json)|};
                               }

                               JsonElement Document(string json)
                               {
                                   using var doc = {|E128414:JsonDocument.Parse(json)|};
                                   return doc.RootElement.Clone();
                               }

                               JsonElement ChangingOptions(string json)
                               {
                                   return JsonSerializer.Deserialize<JsonElement>(
                                       json,
                                       new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                               }

                               JsonElement EscapingRoot(string json)
                               {
                                   using var doc = JsonDocument.Parse(json);
                                   return doc.RootElement;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task JsonElementParseAnalyzer_SkipsUnsupportedInputAndNonDefaultDocumentOptions_WhenNotRewritable()
    {
        return VerifyAsync("""
                           class C
                           {
                               JsonElement Control(string json)
                               {
                                   return {|E128414:JsonSerializer.Deserialize<JsonElement>(json)|};
                               }

                               JsonElement Reader(ref Utf8JsonReader reader)
                               {
                                   return JsonSerializer.Deserialize<JsonElement>(ref reader);
                               }

                               JsonElement DocumentOptions(string json)
                               {
                                   using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true });
                                   return doc.RootElement.Clone();
                               }

                               JsonElement UsingStatement(string json)
                               {
                                   using (var doc = JsonDocument.Parse(json))
                                   {
                                       return doc.RootElement.Clone();
                                   }
                               }
                           }
                           """);
    }
}
