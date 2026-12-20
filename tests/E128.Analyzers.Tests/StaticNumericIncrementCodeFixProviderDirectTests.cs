using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using E128.Analyzers.Design;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class StaticNumericIncrementCodeFixProviderDirectTests
{
    private const string StaticFieldSource = """
        class C
        {
            private static int _counter;
            void M() { _counter++; }
        }
        """;

    private const string LocalSource = """
        class C
        {
            void M()
            {
                int local = 0;
                local++;
            }
        }
        """;

    private static readonly DiagnosticDescriptor Descriptor = new(
        "E128087",
        "Static numeric increment",
        "Static numeric increment",
        "E128-Design",
        DiagnosticSeverity.Warning,
        true);

    private static async Task<string[]> OfferedTitlesAsync(string source, string anchor, int offset, int length)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var references = await ReferenceAssemblies.Net.Net100.ResolveAsync(LanguageNames.CSharp, cancellationToken);

        using var workspace = new AdhocWorkspace();
        var project = workspace.AddProject("TestProject", LanguageNames.CSharp)
            .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            .WithMetadataReferences(references);
        var document = project.AddDocument("Test.cs", SourceText.From(source));

        var tree = await document.GetSyntaxTreeAsync(cancellationToken);
        Assert.NotNull(tree);

        var start = source.IndexOf(anchor, StringComparison.Ordinal) + offset;
        var diagnostic = Diagnostic.Create(Descriptor, Location.Create(tree, new TextSpan(start, length)));

        var actions = new List<CodeAction>();
        var context = new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), cancellationToken);
        await new StaticNumericIncrementCodeFixProvider().RegisterCodeFixesAsync(context);

        return [.. actions.Select(static action => action.Title)];
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Fix_ResolvesTheMutationFromTheOperandIdentifier()
    {
        var titles = await OfferedTitlesAsync(StaticFieldSource, "_counter++;", 0, "_counter".Length);

        string[] expected = ["Use Interlocked.Decrement/Increment", "Remove 'static' keyword"];

        Assert.Equal(expected, titles);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenTheDiagnosticSitsOnANodeThatIsNoMutation()
    {
        var titles = await OfferedTitlesAsync(StaticFieldSource, "class C", "class ".Length, 1);

        Assert.Empty(titles);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenTheMutatedOperandIsALocal()
    {
        var titles = await OfferedTitlesAsync(LocalSource, "local++", 0, "local".Length);

        Assert.Empty(titles);
    }
}
