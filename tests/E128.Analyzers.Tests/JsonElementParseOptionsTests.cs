using System;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class JsonElementParseOptionsTests
{
    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_RejectsNullContext()
    {
        _ = Assert.Throws<ArgumentNullException>(static () => new JsonElementParseAnalyzer().Initialize(null!));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("null")]
    [InlineData("default")]
    [InlineData("default(JsonSerializerOptions)")]
    [InlineData("new JsonSerializerOptions()")]
    [InlineData("new JsonSerializerOptions")]
    [InlineData("new()")]
    public void IsDefaultOptionsArgument_AcceptsDefaultShapes(string text)
    {
        Assert.True(JsonElementParseAnalyzer.IsDefaultOptionsArgument(SyntaxFactory.ParseExpression(text)));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("new JsonSerializerOptions { }")]
    [InlineData("new JsonSerializerOptions { PropertyNameCaseInsensitive = true }")]
    [InlineData("new JsonSerializerOptions(JsonSerializerDefaults.Web)")]
    [InlineData("new(JsonSerializerDefaults.Web)")]
    [InlineData("options")]
    [InlineData("true")]
    [InlineData("\"text\"")]
    public void IsDefaultOptionsArgument_RejectsChangingOrNonDefaultShapes(string text)
    {
        Assert.False(JsonElementParseAnalyzer.IsDefaultOptionsArgument(SyntaxFactory.ParseExpression(text)));
    }
}
