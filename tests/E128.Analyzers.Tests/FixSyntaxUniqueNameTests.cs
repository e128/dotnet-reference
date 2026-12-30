using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class FixSyntaxUniqueNameTests
{
    private const string Source = """
                                  class C
                                  {
                                      void M(int start)
                                      {
                                          var first = 1;
                                          if (start > 0)
                                          {
                                              var inner = 2;
                                          }
                                      }
                                  }
                                  """;

    private static (MethodDeclarationSyntax Method, BlockSyntax Nested) Parse()
    {
        var root = CSharpSyntaxTree.ParseText(Source, cancellationToken: TestContext.Current.CancellationToken)
            .GetRoot(TestContext.Current.CancellationToken);
        var method = root.DescendantNodes().OfType<MethodDeclarationSyntax>().Single();
        var nested = method.DescendantNodes().OfType<IfStatementSyntax>().Single().Statement as BlockSyntax;

        return (method, Assert.IsType<BlockSyntax>(nested));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("start", "start2")]
    [InlineData("first", "first2")]
    [InlineData("inner", "inner2")]
    [InlineData("fresh", "fresh")]
    public void UniqueName_ChecksEveryIdentifierInTheEnclosingMember(string baseName, string expected)
    {
        var (method, _) = Parse();

        Assert.Equal(expected, FixSyntax.UniqueName(method, baseName));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void LocalNameScope_IsTheEnclosingMember()
    {
        var (method, nested) = Parse();

        Assert.Same(method, FixSyntax.LocalNameScope(nested));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void LocalNameScope_IsTheCompilationUnitForATopLevelStatement()
    {
        var root = CSharpSyntaxTree.ParseText(
                "var first = 1;\nif (first > 0)\n{\n    var inner = 2;\n}\n",
                cancellationToken: TestContext.Current.CancellationToken)
            .GetRoot(TestContext.Current.CancellationToken);
        var nested = root.DescendantNodes().OfType<IfStatementSyntax>().Single().Statement;

        var scope = FixSyntax.LocalNameScope(nested);

        Assert.Same(root, scope);
        Assert.Equal("first2", FixSyntax.UniqueName(scope, "first"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void UniqueName_ReadsOnlyTheScopeItReceives()
    {
        var (_, nested) = Parse();

        Assert.Equal("first", FixSyntax.UniqueName(nested, "first"));
        Assert.Equal("inner2", FixSyntax.UniqueName(nested, "inner"));
    }
}
