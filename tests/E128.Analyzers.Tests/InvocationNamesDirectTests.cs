using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class InvocationNamesDirectTests
{
    [Theory]
    [Trait("Category", "CI")]
    [InlineData("Run()", "Run")]
    [InlineData("this.Run()", "Run")]
    [InlineData("C.Run()", "Run")]
    [InlineData("@Run()", "Run")]
    [InlineData("this.@Run()", "Run")]
    [InlineData("Run<int>()", "Run")]
    [InlineData("this.Run<int>()", "Run")]
    [InlineData("global::C.Run()", "Run")]
    [InlineData("_handler()", "_handler")]
    [InlineData("this?.Run()", null)]
    [InlineData("_factories[0]()", null)]
    [InlineData("((System.Action)Run)()", null)]
    public void GetName_ReadsEachSupportedSyntaxForm(string call, string? expected)
    {
        var source = "class C { System.Action _handler; System.Action[] _factories; void Run() { } void Run<T>() { } void M() { " + call + "; } }";
        var invocation = CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken)
            .GetRoot(TestContext.Current.CancellationToken)
            .DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .First();

        Assert.Equal(expected, InvocationNames.GetName(invocation));
    }
}
