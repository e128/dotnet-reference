using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class LoopHoistHelperDirectTests
{
    private const string MethodTemplate = """
                                          class C
                                          {
                                              int _v;
                                              static void Use(int v) { }
                                              void M(int n, bool flag) { BODY }
                                          }
                                          """;

    [Fact]
    [Trait("Category", "CI")]
    public void TryHoistExpression_Hoists_WhenTheReadSymbolIsDeclaredInAnotherTree()
    {
        var (model, root) = Compile(
            "partial class C { static void Use(int v) { } void M() { for (var i = 0; i < 3; i++) { Use(n * 2); } } }",
            "partial class C(int n) { }");
        var loop = FirstLoop(root);
        var expression = root.DescendantNodes().OfType<BinaryExpressionSyntax>()
            .Single(static binary => string.Equals(binary.ToString(), "n * 2", StringComparison.Ordinal));

        var result = LoopHoistHelper.TryHoistExpression(
            root, loop, expression, ["hoisted"], model, TestContext.Current.CancellationToken);

        var text = Assert.IsType<SyntaxNode>(result, exactMatch: false).NormalizeWhitespace().ToFullString();
        Assert.Contains("var hoisted = n * 2;", text, StringComparison.Ordinal);
        Assert.Contains("Use(hoisted);", text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void TryHoistExpression_Declines_WhenTheLoopWritesThroughAnElementAccess()
    {
        var (model, root) = Compile(
            "class C { int[] buf = new int[4]; void M() { for (var i = 0; i < 3; i++) { buf[i] = buf.Length; } } }");
        var expression = root.DescendantNodes().OfType<MemberAccessExpressionSyntax>()
            .Single(static access => string.Equals(access.ToString(), "buf.Length", StringComparison.Ordinal));

        var result = LoopHoistHelper.TryHoistExpression(
            root, FirstLoop(root), expression, ["length"], model, TestContext.Current.CancellationToken);

        Assert.Null(result);
    }

    [Theory]
    [InlineData("if (flag) for (var i = 0; i < n; i++) { var v = n * 2; Use(v); }")]
    [InlineData("for (var i = 0; i < n; i++) { int a = n, b = n; Use(a + b); }")]
    [InlineData("for (var i = 0; i < n; i++) { int a; a = n; Use(a); }")]
    [InlineData("{ int v = 0; Use(v); } for (var i = 0; i < n; i++) { var v = n * 2; Use(v); }")]
    [InlineData("for (var i = 0; i < n; i++) { var _v = n * 2; Use(_v); }")]
    [Trait("Category", "CI")]
    public void TryHoistDeclaration_Declines_WhenTheShapeOrNameIsUnsafe(string body)
    {
        var (model, root) = Compile(MethodTemplate.Replace("BODY", body, StringComparison.Ordinal));
        var loop = FirstLoop(root);
        var declaration = loop.DescendantNodes().OfType<LocalDeclarationStatementSyntax>().First();

        var result = LoopHoistHelper.TryHoistDeclaration(
            root, loop, declaration, model, TestContext.Current.CancellationToken);

        Assert.Null(result);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void TryHoistDeclaration_MovesAnInvariantLocalBeforeTheLoop()
    {
        var (model, root) = Compile(MethodTemplate.Replace(
            "BODY", "for (var i = 0; i < n; i++) { var v = n * 2; Use(v + i); }", StringComparison.Ordinal));
        var loop = FirstLoop(root);
        var declaration = loop.DescendantNodes().OfType<LocalDeclarationStatementSyntax>().First();

        var result = LoopHoistHelper.TryHoistDeclaration(
            root, loop, declaration, model, TestContext.Current.CancellationToken);

        var text = Assert.IsType<SyntaxNode>(result, exactMatch: false).NormalizeWhitespace().ToFullString();
        Assert.True(text.IndexOf("var v = n * 2;", StringComparison.Ordinal)
                    < text.IndexOf("for (", StringComparison.Ordinal));
        Assert.Contains("Use(v + i);", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Cached,fresh", "fresh")]
    [InlineData("other,Cached", "other")]
    [InlineData("Cached", null)]
    [InlineData("count,next", "next")]
    [InlineData("i", null)]
    [Trait("Category", "CI")]
    public void PickUniqueName_SkipsLocalFunctionParameterAndDeclaratorNames(string candidates, string? expected)
    {
        var (model, root) = Compile(
            "class C { void M(int count) { int Cached() => 1; for (var i = 0; i < 2; i++) { } } }");

        ArgumentNullException.ThrowIfNull(candidates);
        var picked = LoopHoistHelper.PickUniqueName(candidates.Split(','), FirstLoop(root), model);

        Assert.Equal(expected, picked);
    }

    [Theory]
    [InlineData("if (int.TryParse(\"1\", out var found)) { }")]
    [InlineData("if (o is string found) { }")]
    [InlineData("foreach (var found in new int[0]) { }")]
    [InlineData("try { } catch (System.Exception found) { }")]
    [InlineData("var (found, other) = (1, 2);")]
    [Trait("Category", "CI")]
    public void PickUniqueName_SkipsNamesDeclaredLaterInNestedScopes(string laterStatement)
    {
        var (model, root) = Compile(
            "class C { void M(object o) { for (var i = 0; i < 2; i++) { } " + laterStatement + " } }");

        var picked = LoopHoistHelper.PickUniqueName(["found", "next"], FirstLoop(root), model);

        Assert.Equal("next", picked);
    }

    private static StatementSyntax FirstLoop(SyntaxNode root)
    {
        return root.DescendantNodes().OfType<StatementSyntax>()
            .First(static statement => statement is ForStatementSyntax or ForEachStatementSyntax or WhileStatementSyntax);
    }

    private static (SemanticModel Model, SyntaxNode Root) Compile(params string[] sources)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var trees = sources.Select(source => CSharpSyntaxTree.ParseText(source, cancellationToken: cancellationToken)).ToArray();
        var compilation = CSharpCompilation.Create(
            "HoistFixture",
            trees,
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        Assert.DoesNotContain(compilation.GetDiagnostics(cancellationToken), static issue => issue.Severity is DiagnosticSeverity.Error);
        return (compilation.GetSemanticModel(trees[0]), trees[0].GetRoot(cancellationToken));
    }
}
