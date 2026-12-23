using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using E128.Analyzers.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BranchCoverageExtraGroupBLowValueTestCodeFixTests
{
    private static readonly DiagnosticDescriptor Rule = new(
        LowValueTestAnalyzer.SuggestionDiagnosticId,
        "title",
        "message",
        "Testing",
        DiagnosticSeverity.Info,
        true);

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenTheDiagnosticIsNotInsideAMethod()
    {
        const string code = """
                            public sealed class Subject
                            {
                                public static int Zero() => 0;
                            }
                            """;

        var cancellationToken = TestContext.Current.CancellationToken;
        using var workspace = new AdhocWorkspace();
        var document = workspace.AddProject("TestProject", LanguageNames.CSharp)
            .AddDocument("Test.cs", SourceText.From(code));
        var root = await document.GetSyntaxRootAsync(cancellationToken);
        Assert.NotNull(root);

        var type = root.DescendantNodes().OfType<ClassDeclarationSyntax>().First();
        var diagnostic = Diagnostic.Create(Rule, type.Identifier.GetLocation());
        var actions = new List<CodeAction>();
        await new LowValueTestCodeFixProvider().RegisterCodeFixesAsync(
            new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), cancellationToken));

        Assert.Empty(actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void RemoveMethod_ReturnsRootWhenTheMethodIsNotInAType()
    {
        var root = CSharpSyntaxTree.ParseText(
            "class C { void M() { } }",
            cancellationToken: TestContext.Current.CancellationToken).GetRoot(TestContext.Current.CancellationToken);
        var detached = SyntaxFactory.MethodDeclaration(
            SyntaxFactory.PredefinedType(SyntaxFactory.Token(SyntaxKind.VoidKeyword)),
            "Detached");

        var result = LowValueTestCodeFixProvider.RemoveMethod(root, detached);

        Assert.NotNull(result);
        Assert.Contains("class C", result.ToFullString(), System.StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void RemoveMethod_ReturnsRootWhenRootRemovalReturnsNull()
    {
        var detached = SyntaxFactory.MethodDeclaration(
            SyntaxFactory.PredefinedType(SyntaxFactory.Token(SyntaxKind.VoidKeyword)),
            "Detached");

        var result = LowValueTestCodeFixProvider.RemoveMethod(detached, detached);

        Assert.Same(detached, result);
    }
}
