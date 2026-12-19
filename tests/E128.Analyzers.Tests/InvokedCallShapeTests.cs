using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class InvokedCallShapeTests
{
    [Theory]
    [InlineData("a.B()", 0, "B", "a")]
    [InlineData("a?.B()", 0, "B", "a")]
    [InlineData("B()", 0, "B", null)]
    [InlineData("B<int>()", 0, "B", null)]
    [InlineData("fns[0]()", 0, null, null)]
    [InlineData("Get()()", 0, null, null)]
    [InlineData("a?.B().C()", 0, "C", ".B()")]
    [InlineData("a?.B().C()", 1, "B", null)]
    [InlineData("F()?.G()", 0, "F", null)]
    [InlineData("F()?.G()", 1, "G", "F()")]
    [Trait("Category", "CI")]
    public void NameAndReceiver_ReadEveryInvocationShape(string expression, int index, string? name, string? receiver)
    {
        var invocation = Invocation(expression, index);

        Assert.Equal(name, InvokedCall.GetName(invocation));
        Assert.Equal(receiver, InvokedCall.GetReceiver(invocation)?.ToString());
    }

    [Theory]
    [InlineData("a.B()", 0, "a.B()")]
    [InlineData("a?.B()", 0, "a?.B()")]
    [InlineData("a?.B().C()", 0, "a?.B().C()")]
    [InlineData("a?.B().C()", 1, ".B()")]
    [InlineData("F()?.G()", 0, "F()")]
    [InlineData("F()?.G()", 1, "F()?.G()")]
    [Trait("Category", "CI")]
    public void Location_CoversTheWholeConditionalAccessOnlyForTheWhenNotNullCall(string expression, int index, string expected)
    {
        var invocation = Invocation(expression, index);
        var span = InvokedCall.GetLocation(invocation).SourceSpan;

        Assert.Equal(expected, invocation.SyntaxTree.GetText(TestContext.Current.CancellationToken).ToString(span));
    }

    private static InvocationExpressionSyntax Invocation(string expression, int index)
    {
        var tree = CSharpSyntaxTree.ParseText(
            "class C { void M() { _ = " + expression + "; } }",
            cancellationToken: TestContext.Current.CancellationToken);

        return tree.GetRoot(TestContext.Current.CancellationToken)
            .DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .ElementAt(index);
    }
}
