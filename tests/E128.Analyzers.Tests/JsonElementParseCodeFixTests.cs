using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class JsonElementParseCodeFixTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task JsonElementParseCodeFix_RewritesBothShapes_WhenDefaultOptions()
    {
        return CodeFixTestRunner.RunAsync<JsonElementParseAnalyzer, JsonElementParseCodeFixProvider>(
            """
            using System.Text.Json;

            class C
            {
                JsonElement Serializer(string json)
                {
                    return {|E128414:JsonSerializer.Deserialize<JsonElement>(json)|};
                }

                JsonElement Document(string json)
                {
                    using var doc = {|E128414:JsonDocument.Parse(json)|};
                    return doc.RootElement.Clone();
                }
            }
            """,
            """
            using System.Text.Json;

            class C
            {
                JsonElement Serializer(string json)
                {
                    return JsonElement.Parse(json);
                }

                JsonElement Document(string json)
                {
                    return JsonElement.Parse(json);
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task JsonElementParseCodeFix_RewritesDocumentMemoryInput_WhenDefaultOptions()
    {
        return CodeFixTestRunner.RunAsync<JsonElementParseAnalyzer, JsonElementParseCodeFixProvider>(
            """
            using System;
            using System.Text.Json;

            class C
            {
                JsonElement Document(ReadOnlyMemory<byte> utf8)
                {
                    using var doc = {|E128414:JsonDocument.Parse(utf8)|};
                    return doc.RootElement.Clone();
                }
            }
            """,
            """
            using System;
            using System.Text.Json;

            class C
            {
                JsonElement Document(ReadOnlyMemory<byte> utf8)
                {
                    return JsonElement.Parse(utf8.Span);
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }
}
