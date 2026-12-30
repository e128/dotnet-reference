using System;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class SyntaxBoundaryDirectTests
{
    [Theory]
    [Trait("Category", "CI")]
    [InlineData("void M() { Target(); }", "MethodDeclaration", "MethodDeclaration")]
    [InlineData("C() { Target(); }", "ConstructorDeclaration", "ConstructorDeclaration")]
    [InlineData("void M() { System.Action a = () => Target(); }", "MethodDeclaration", "ParenthesizedLambdaExpression")]
    [InlineData("void M() { System.Action a = delegate { Target(); }; }", "MethodDeclaration", "AnonymousMethodExpression")]
    [InlineData("void M() { void L() { Target(); } }", "LocalFunctionStatement", "LocalFunctionStatement")]
    [InlineData("void M() { void L() { System.Action a = () => Target(); } }", "LocalFunctionStatement", "ParenthesizedLambdaExpression")]
    [InlineData("int P { get { Target(); return 0; } }", "GetAccessorDeclaration", "GetAccessorDeclaration")]
    [InlineData("System.Action F = () => Target();", null, "ParenthesizedLambdaExpression")]
    [InlineData("int P => Target();", null, null)]
    public void FunctionLookups_NameTheExpectedBoundary(string member, string? expectedMember, string? expectedFunction)
    {
        var target = FindTarget("class C { static int Target() => 0; " + member + " }");

        Assert.Equal(expectedMember, SyntaxBoundary.FindContainingMember(target)?.Kind().ToString());
        Assert.Equal(expectedFunction, SyntaxBoundary.FindInnermostFunction(target)?.Kind().ToString());
    }

    private static InvocationExpressionSyntax FindTarget(string source)
    {
        return CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken)
            .GetRoot(TestContext.Current.CancellationToken)
            .DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .Single(static invocation => string.Equals(invocation.Expression.ToString(), "Target", StringComparison.Ordinal));
    }
}
