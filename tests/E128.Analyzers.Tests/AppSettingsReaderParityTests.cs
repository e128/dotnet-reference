using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Text.Json;
using E128.Analyzers.Reliability;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class AppSettingsReaderParityTests
{
    private static JsonDocumentOptions LoaderOptions => new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip
    };

    private static bool KeyReaderAccepts(string json)
    {
        return AppSettingsKeyReader.TryRead(json, ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal));
    }

    private static bool SecretReaderAccepts(string json)
    {
        return AppSettingsSecretReader.TryRead(json, []);
    }

    private static bool LoaderAccepts(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json, LoaderOptions);

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("1/* } */,\"b\":\"s\"", true)]
    [InlineData("true/* x */,\"b\":\"s\"", true)]
    [InlineData("1 // c\r,\"b\":2", true)]
    [InlineData("1e5,\"b\":[true,false,null,-0.5,0]", true)]
    [InlineData("foo", false)]
    [InlineData("tru", false)]
    [InlineData("01", false)]
    [InlineData("1.", false)]
    [InlineData("-", false)]
    [InlineData("1e", false)]
    [InlineData("\"x\ty\"", false)]
    [InlineData("\"\\u 41 \"", false)]
    [InlineData("\"\\u+041\"", false)]
    public void BothReadersAgreeWithTheFrameworkLoader(string objectContentsAfterFirstKey, bool expected)
    {
        var json = ObjectWith(objectContentsAfterFirstKey);
        Assert.Equal(expected, LoaderAccepts(json));
        Assert.Equal(expected, KeyReaderAccepts(json));
        Assert.Equal(expected, SecretReaderAccepts(json));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void SecretReader_ReadsValuesAfterACommentThatFollowsALiteral()
    {
        var values = new List<AppSettingsValue>();

        Assert.True(AppSettingsSecretReader.TryRead(ObjectWith("1/* } */,\"b\":\"s\""), values));

        var value = Assert.Single(values);
        Assert.Equal("b", value.Key);
        Assert.Equal("s", value.Value);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void KeyReader_YieldsKeysAfterALineCommentEndedByACarriageReturn()
    {
        var keys = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);

        Assert.True(AppSettingsKeyReader.TryRead(ObjectWith("1 // c\r,\"b\":2"), keys));

        Assert.True(keys.SetEquals(["a", "b"]));
    }

    private static string ObjectWith(string objectContentsAfterFirstKey)
    {
        return "{\"a\":" + objectContentsAfterFirstKey + "}";
    }
}
