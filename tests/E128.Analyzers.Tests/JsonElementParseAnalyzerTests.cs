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

    [Fact]
    [Trait("Category", "CI")]
    public Task JsonElementParseAnalyzer_ReportsDefaultOptionsShapes_AndSkipsChangingOptions()
    {
        return VerifyAsync("""
                           class C
                           {
                               JsonElement NullLiteral(string json) => {|E128414:JsonSerializer.Deserialize<JsonElement>(json, options: null)|};

                               JsonElement DefaultLiteral(string json) => {|E128414:JsonSerializer.Deserialize<JsonElement>(json, options: default)|};

                               JsonElement DefaultExpression(string json) => {|E128414:JsonSerializer.Deserialize<JsonElement>(json, default(JsonSerializerOptions))|};

                               JsonElement EmptyCreation(string json) => {|E128414:JsonSerializer.Deserialize<JsonElement>(json, new JsonSerializerOptions())|};

                               JsonElement ImplicitCreation(string json) => {|E128414:JsonSerializer.Deserialize<JsonElement>(json, options: new())|};

                               JsonElement NamedOptionsSecond(string json) => {|E128414:JsonSerializer.Deserialize<JsonElement>(json, options: null)|};

                               JsonElement ChangingVariable(string json, JsonSerializerOptions options) => JsonSerializer.Deserialize<JsonElement>(json, options);

                               JsonElement ChangingCreation(string json) => JsonSerializer.Deserialize<JsonElement>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web));

                               JsonElement EmptyInitializer(string json) => JsonSerializer.Deserialize<JsonElement>(json, new JsonSerializerOptions { });

                               JsonElement ImplicitInitializer(string json) => JsonSerializer.Deserialize<JsonElement>(json, options: new() { PropertyNameCaseInsensitive = true });
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task JsonElementParseAnalyzer_ReportsSpanInputs_AndSkipsUnsupportedInputTypes()
    {
        return VerifyAsync("""
                           class C
                           {
                               JsonElement SpanBytes(System.ReadOnlySpan<byte> json) => {|E128414:JsonSerializer.Deserialize<JsonElement>(json)|};

                               JsonElement SpanChars(System.ReadOnlySpan<char> json) => {|E128414:JsonSerializer.Deserialize<JsonElement>(json)|};

                               JsonElement StreamInput(System.IO.Stream json) => JsonSerializer.Deserialize<JsonElement>(json);

                               int OtherType(string json) => JsonSerializer.Deserialize<int>(json);

                               JsonElement ByteMemory(System.ReadOnlyMemory<byte> json)
                               {
                                   using var doc = {|E128414:JsonDocument.Parse(json)|};
                                   return doc.RootElement.Clone();
                               }

                               JsonElement CharMemory(System.ReadOnlyMemory<char> json)
                               {
                                   using var doc = {|E128414:JsonDocument.Parse(json)|};
                                   return doc.RootElement.Clone();
                               }

                               JsonElement StreamDocument(System.IO.Stream json)
                               {
                                   using var doc = JsonDocument.Parse(json);
                                   return doc.RootElement.Clone();
                               }

                               JsonElement SequenceDocument(System.Buffers.ReadOnlySequence<byte> json)
                               {
                                   using var doc = JsonDocument.Parse(json);
                                   return doc.RootElement.Clone();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task JsonElementParseAnalyzer_SkipsDocumentShapesThatAreNotAReturnedClone()
    {
        return VerifyAsync("""
                           class C
                           {
                               JsonElement Arrow(string json) => JsonDocument.Parse(json).RootElement.Clone();

                               JsonElement MultipleVariables(string json)
                               {
                                   JsonDocument first = JsonDocument.Parse(json), second = JsonDocument.Parse(json);
                                   return first.RootElement.Clone();
                               }

                               JsonElement Assigned(string json)
                               {
                                   JsonDocument doc;
                                   doc = JsonDocument.Parse(json);
                                   return doc.RootElement.Clone();
                               }

                               void Trailing(string json)
                               {
                                   var doc = JsonDocument.Parse(json);
                               }

                               void NextIsExpression(string json)
                               {
                                   var doc = JsonDocument.Parse(json);
                                   doc.Dispose();
                               }

                               void ReturnVoid(string json)
                               {
                                   var doc = JsonDocument.Parse(json);
                                   return;
                               }

                               JsonElement LocalRoot(string json, JsonElement root)
                               {
                                   var doc = JsonDocument.Parse(json);
                                   return root.Clone();
                               }

                               JsonElement OtherDocument(string json, JsonDocument other)
                               {
                                   var doc = JsonDocument.Parse(json);
                                   return other.RootElement.Clone();
                               }
                           }
                           """);
    }
}
