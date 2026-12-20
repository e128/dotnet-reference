using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class JsonElementParseBranchCoverageTests
{
    private const string UnrelatedMethodsSource = """
                                                  class Other
                                                  {
                                                      public static T Deserialize<T>(string json) => throw null;

                                                      public static JsonElement Parse(string json) => throw null;
                                                  }

                                                  class C
                                                  {
                                                      JsonElement A(string json) => Other.Deserialize<JsonElement>(json);

                                                      JsonElement B(string json) => Other.Parse(json);
                                                  }
                                                  """;

    private const string NonStringInputSource = """
                                                class C
                                                {
                                                    JsonElement TypeInfo(
                                                        string json,
                                                        System.Text.Json.Serialization.Metadata.JsonTypeInfo<JsonElement> info)
                                                    {
                                                        return JsonSerializer.Deserialize(json, info);
                                                    }

                                                    JsonElement Receiver(JsonElement element)
                                                    {
                                                        return element.Deserialize<JsonElement>();
                                                    }
                                                }
                                                """;

    private const string SwappedNamedSource = """
                                              class C
                                              {
                                                  JsonElement Serializer(string json)
                                                  {
                                                      return {|E128414:JsonSerializer.Deserialize<JsonElement>(options: null, json: json)|};
                                                  }

                                                  JsonElement NamedDocument(string json)
                                                  {
                                                      using var doc = {|E128414:JsonDocument.Parse(options: default, json: json)|};
                                                      return doc.RootElement.Clone();
                                                  }

                                                  JsonElement PositionalDocument(string json)
                                                  {
                                                      using var doc = {|E128414:JsonDocument.Parse(json, default)|};
                                                      return doc.RootElement.Clone();
                                                  }
                                              }
                                              """;

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<JsonElementParseAnalyzer>("using System.Text.Json;\n\n" + code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenDeserializeAndParseBelongToAnotherType()
    {
        return VerifyAsync(UnrelatedMethodsSource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenDeserializeTakesTypeInfoOrJsonElementReceiver()
    {
        return VerifyAsync(NonStringInputSource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenNamedArgumentsAppearInReverseOrder()
    {
        return VerifyAsync(SwappedNamedSource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenPositionalOptionsFollowNamedInput()
    {
        return VerifyAsync("""
                           class C
                           {
                               JsonElement M(string json)
                               {
                                   return {|E128414:JsonSerializer.Deserialize<JsonElement>(json: json, new JsonSerializerOptions())|};
                               }
                           }
                           """);
    }
}
