using System;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace E128.Analyzers.Tests;

/// <summary>
///     Pins the walk boundary of each named loop query in <see cref="LoopContext" />. The
///     queries replaced private copies whose boundaries differed, so each row fixes the copy's
///     contract.
/// </summary>
public sealed class LoopContextBoundaryTests
{
    private static InvocationExpressionSyntax Target(string body)
    {
        var tree = CSharpSyntaxTree.ParseText(
            "class C { void M(int[] items, (int, int)[] pairs, System.Action<int> use) { " + body + " } }",
            cancellationToken: TestContext.Current.CancellationToken);
        return tree.GetRoot(TestContext.Current.CancellationToken)
            .DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .Single(static call => string.Equals(call.Expression.ToString(), "Target", StringComparison.Ordinal));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("Target();", false, false, false)]
    [InlineData("for (;;) { Target(); }", true, true, true)]
    [InlineData("foreach (var item in items) { Target(); }", true, true, true)]
    [InlineData("foreach (var (a, b) in pairs) { Target(); }", true, true, true)]
    [InlineData("while (true) { Target(); }", true, true, true)]
    [InlineData("do { Target(); } while (true);", true, true, true)]
    [InlineData("for (var i = Target(); ;) { }", true, true, true)]
    [InlineData("for (;;) { use = x => Target(); }", true, false, true)]
    [InlineData("for (;;) { void Local() { Target(); } }", false, false, true)]
    public void NamedQueries_KeepTheirBoundaries(
        string body,
        bool anyLoop,
        bool sameFunction,
        bool throughFunctions)
    {
        var node = Target(body);

        Assert.Equal(anyLoop, LoopContext.IsWithinAnyLoop(node));
        Assert.Equal(sameFunction, LoopContext.IsWithinLoopInSameFunction(node));
        Assert.Equal(throughFunctions, LoopContext.IsWithinLoopOrOutsideMethod(node));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void IsWithinLoopOrOutsideMethod_IsTrueOutsideAMethod()
    {
        var tree = CSharpSyntaxTree.ParseText(
            "class C { C() { Target(); } }",
            cancellationToken: TestContext.Current.CancellationToken);
        var node = tree.GetRoot(TestContext.Current.CancellationToken).DescendantNodes().OfType<InvocationExpressionSyntax>().Single();

        Assert.True(LoopContext.IsWithinLoopOrOutsideMethod(node));
        Assert.False(LoopContext.IsWithinAnyLoop(node));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void IsWithinLoopBeneath_StopsAtTheScope()
    {
        var node = Target("while (true) { { Target(); } }");
        var loop = node.Ancestors().OfType<WhileStatementSyntax>().Single();
        var innerBlock = node.Ancestors().OfType<BlockSyntax>().First();

        Assert.True(LoopContext.IsWithinLoopBeneath(node, Assert.IsType<BlockSyntax>(loop.Parent)));
        Assert.False(LoopContext.IsWithinLoopBeneath(node, innerBlock));
        Assert.False(LoopContext.IsWithinLoopBeneath(node, loop));
    }
}
