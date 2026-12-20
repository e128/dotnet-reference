using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using E128.Analyzers.Design;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class MutableStaticReadonlyArrayCodeFixLocationTests
{
    private const string Source = """
        class C
        {
            private static readonly string[] Names = ["a", "b"];

            private static readonly System.Collections.Generic.List<string> Items = new();
        }
        """;

    private static async Task<int> CountActionsAsync(string location)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var references = await ReferenceAssemblies.Net.Net100.ResolveAsync(LanguageNames.CSharp, cancellationToken);

        using var workspace = new AdhocWorkspace();
        var document = workspace.AddProject("TestProject", LanguageNames.CSharp)
            .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            .WithMetadataReferences(references)
            .AddDocument("Test.cs", SourceText.From(Source));

        var root = await document.GetSyntaxRootAsync(cancellationToken);
        Assert.NotNull(root);
        var reported = location switch
        {
            "class" => root.DescendantNodes().OfType<ClassDeclarationSyntax>().First().Identifier.GetLocation(),
            "list" => root.DescendantNodes().OfType<FieldDeclarationSyntax>().Last().Declaration.GetLocation(),
            _ => root.DescendantNodes().OfType<FieldDeclarationSyntax>().First().Declaration.GetLocation(),
        };
        var diagnostic = Diagnostic.Create(
            new MutableStaticReadonlyArrayAnalyzer().SupportedDiagnostics[0],
            reported,
            "Names",
            "string");

        var actions = new List<CodeAction>();
        await new MutableStaticReadonlyArrayCodeFixProvider().RegisterCodeFixesAsync(
            new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), cancellationToken));

        return actions.Count;
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Fix_IsOffered_ForTheReportedArrayField()
    {
        Assert.Equal(1, await CountActionsAsync("array"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Fix_IsDeclined_WhenTheDiagnosticIsNotOnAFieldDeclaration()
    {
        Assert.Equal(0, await CountActionsAsync("class"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Fix_IsDeclined_WhenTheReportedFieldIsNotAnArray()
    {
        Assert.Equal(0, await CountActionsAsync("list"));
    }
}
