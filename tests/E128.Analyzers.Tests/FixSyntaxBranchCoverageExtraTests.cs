using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class FixSyntaxBranchCoverageExtraTests
{
    [Theory]
    [Trait("Category", "CI")]
    [InlineData("value", true)]
    [InlineData("value.Member", true)]
    [InlineData("this", true)]
    [InlineData("Make()", false)]
    [InlineData("(value)", false)]
    [InlineData("value[0]", false)]
    public void IsSimpleReceiver_AcceptsOnlyRepeatableReceivers(string text, bool expected)
    {
        Assert.Equal(expected, FixSyntax.IsSimpleReceiver(SyntaxFactory.ParseExpression(text)));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void IsSimpleReceiver_AcceptsABaseExpression()
    {
        var memberAccess = Assert.IsType<MemberAccessExpressionSyntax>(
            SyntaxFactory.ParseExpression("base.Member"));
        var receiver = Assert.IsType<BaseExpressionSyntax>(memberAccess.Expression);

        Assert.True(FixSyntax.IsSimpleReceiver(receiver));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("ObsoleteAttribute", "Obsolete")]
    [InlineData("Obsolete", "Obsolete")]
    [InlineData("Attribute", "")]
    public void TrimAttributeSuffix_RemovesOnlyTheTrailingAttributeSuffix(string name, string expected)
    {
        Assert.Equal(expected, FixSyntax.TrimAttributeSuffix(name));
    }
}
