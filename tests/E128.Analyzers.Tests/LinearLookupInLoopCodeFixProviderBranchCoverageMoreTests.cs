using System.Collections.Generic;
using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class LinearLookupInLoopCodeFixProviderBranchCoverageMoreTests
{
    /// <summary>
    ///     Asserts that the provider offers no action for the reported diagnostic.
    /// </summary>
    private static async Task AssertNoFixOfferedAsync(string source)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var references = await ReferenceAssemblies.Net.Net100.ResolveAsync(LanguageNames.CSharp, cancellationToken);

        using var workspace = new AdhocWorkspace();
        var project = workspace.AddProject("TestProject", LanguageNames.CSharp)
            .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            .WithMetadataReferences(references);
        var document = project.AddDocument("Test.cs", SourceText.From(source));

        var compilation = await document.Project.GetCompilationAsync(cancellationToken);
        Assert.NotNull(compilation);

        var diagnostics = await compilation
            .WithAnalyzers([new LinearLookupInLoopAnalyzer()])
            .GetAnalyzerDiagnosticsAsync(cancellationToken);
        var diagnostic = Assert.Single(diagnostics);

        var actions = new List<CodeAction>();
        var context = new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), cancellationToken);
        await new LinearLookupInLoopCodeFixProvider().RegisterCodeFixesAsync(context);

        Assert.Empty(actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheReceiverIsAMemberAccess()
    {
        const string code = """
            using System.Collections.Generic;
            class C
            {
                private readonly List<int> items = new();

                void M(List<int> source)
                {
                    foreach (var item in source)
                    {
                        _ = this.items.Contains(item);
                    }
                }
            }
            """;

        return AssertNoFixOfferedAsync(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheLookupLambdaIsAFieldInitializer()
    {
        const string code = """
            using System.Collections.Generic;
            using System.Linq;
            class C
            {
                static readonly List<int> Other = new();
                static readonly List<int> Source = new();
                static readonly int[] Result = Source.Where(x => Other.Contains(x)).ToArray();
            }
            """;

        return AssertNoFixOfferedAsync(code);
    }
}
