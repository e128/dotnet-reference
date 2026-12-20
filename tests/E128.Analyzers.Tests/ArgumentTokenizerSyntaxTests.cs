using System;
using System.Linq;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ArgumentTokenizerSyntaxTests
{
    [Fact]
    [Trait("Category", "CI")]
    public void TryTokenize_PreservesHoleExpressionsAcrossQuotedAndUnquotedArguments()
    {
        var source = SyntaxFactory.ParseExpression("$\"  prefix{left} \\\"{first} {last}\\\" {value}  \"");

        var tokens = ArgumentTokenizer.TryTokenize(source);

        Assert.NotNull(tokens);
        Assert.Equal(3, tokens.Count);
        Assert.Equal("$\"prefix{left}\"", tokens[0].ToString());
        Assert.Equal("$\"{first} {last}\"", tokens[1].ToString());
        Assert.Equal("value", tokens[2].ToString());
    }

    [Theory]
    [InlineData("\"   \"")]
    [InlineData("\"one \\\"two\"")]
    [InlineData("$\"{value,5}\"")]
    [InlineData("$\"{value:X}\"")]
    [InlineData("null")]
    [Trait("Category", "CI")]
    public void TryTokenize_DeclinesUnsupportedOrEmptyArguments(string source)
    {
        Assert.Null(ArgumentTokenizer.TryTokenize(SyntaxFactory.ParseExpression(source)));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void TryTokenize_UsesLiteralValuesAfterRemovingGroupingQuotes()
    {
        var expression = SyntaxFactory.ParseExpression("\"one \\\"two words\\\" three\"");

        var tokens = ArgumentTokenizer.TryTokenize(expression);

        Assert.NotNull(tokens);
        var values = tokens.Select(static token => Assert.IsType<LiteralExpressionSyntax>(token).Token.ValueText);
        Assert.Equal(["one", "two words", "three"], values, StringComparer.Ordinal);
    }
}
