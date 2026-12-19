using System;
using System.Collections.Generic;
using System.Linq;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class AppSettingsSecretReaderDirectTests
{
    private static bool TryRead(string json, out List<AppSettingsValue> values)
    {
        values = [];
        return AppSettingsSecretReader.TryRead(json, values);
    }

    private static string[] Paths(string json)
    {
        Assert.True(TryRead(json, out var values));

        return [.. values.Select(static value => value.Key)];
    }

    [Fact]
    [Trait("Category", "CI")]
    public void NestedObjectsAndArrays_YieldColonPathsForStringValues()
    {
        Assert.Equal(
            ["A:B:0", "A:B:2:C", "D"],
            Paths(/*lang=json,strict*/ """{ "A": { "B": [ "x", 1, { "C": "y" } ] }, "D": "z" }"""));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void TopLevelValues_YieldRootPaths()
    {
        Assert.Equal([string.Empty], Paths("\"top\""));
        Assert.Equal(["0", "1:0"], Paths("""["a", ["b"]]"""));
        Assert.Empty(Paths("42"));
        Assert.Empty(Paths("true"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Value_CarriesTheDecodedTextAndTheQuotedSpan()
    {
        const string json = "\uFEFF{ \"Key\": \"v\\u0061l\" }";

        Assert.True(TryRead(json, out var values));

        var value = Assert.Single(values);
        Assert.Equal("Key", value.Key);
        Assert.Equal("val", value.Value);
        Assert.Equal<char>("\"v\\u0061l\"".AsSpan(), json.AsSpan(value.Span.Start, value.Span.Length));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Escapes_DecodeToTheirCharacters()
    {
        Assert.True(TryRead(/*lang=json,strict*/ """{"K":"a\"b\\c\/d\b\f\n\r\t\u0041"}""", out var values));

        Assert.Equal("a\"b\\c/d\b\f\n\r\tA", Assert.Single(values).Value);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void EscapedKeys_DecodeIntoThePath()
    {
        Assert.Equal(["ab"], Paths(/*lang=json,strict*/ """{ "a\u0062": "v" }"""));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Literals_AreSkippedUntilAFramingCharacter()
    {
        Assert.Equal(
            ["0", "5", "6:k"],
            Paths(/*lang=json,strict*/ "[\"s0\",1\t,2\r,3\n,4 ,\"s5\",{\"k\":\"v\",\"n\":7},8]"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Comments_AreSkippedBetweenTokens()
    {
        Assert.Equal(
            ["A"],
            Paths(/*lang=json*/ "// lead\r\n{ /* a */ \"A\" /* b */ : // c\n \"x\", /* d */ }\n// tail"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void EmptyAndTrailingCommaContainers_AreAccepted()
    {
        Assert.Equal(
            ["C:0"],
            Paths(/*lang=json*/ """{ "A": [], "B": {}, "C": [ "x", ], }"""));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void TheTextEndingInsideABlockComment_ReadsTheValuesBeforeIt()
    {
        Assert.Equal(["A"], Paths("""{ "A": "x" } /* never closed"""));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("")]
    [InlineData("\uFEFF")]
    [InlineData("{ \"A\" \"x\" }")]
    [InlineData("{ \"A\": \"x\", \"B\" }")]
    [InlineData(/*lang=json*/ "{ A: 1 }")]
    [InlineData("{ \"A\": }")]
    [InlineData("{ \"A\": \"x\" \"B\": \"y\" }")]
    [InlineData("{ \"A\": \"x\"")]
    [InlineData("[ \"a\" \"b\" ]")]
    [InlineData("[ \"a\"")]
    [InlineData("[ , ]")]
    [InlineData("{ \"A\": \"\\x\" }")]
    [InlineData("{ \"A\": \"\\u12G4\" }")]
    [InlineData("{ \"A\": \"\\u12")]
    [InlineData("{ \"A\": \"\\")]
    [InlineData("{ \"A\": \"open")]
    [InlineData("{ \"A")]
    [InlineData("{} {}")]
    [InlineData("{ \"A\": \"x\" } /")]
    [InlineData("{ \"A\": \"x\" } /x")]
    public void MalformedDocuments_AreRejectedWithNoValues(string json)
    {
        Assert.False(TryRead(json, out var values));
        Assert.Empty(values);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Failure_ClearsValuesReadBeforeTheError()
    {
        Assert.False(TryRead("""{ "Ok": "v", "Bad": "\x" }""", out var values));
        Assert.Empty(values);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Nesting_IsLimitedToSixtyFourLevels()
    {
        Assert.True(TryRead(new string('[', 64) + new string(']', 64), out _));
        Assert.False(TryRead(new string('[', 65) + new string(']', 65), out var values));
        Assert.Empty(values);
    }
}
