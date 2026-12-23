using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using E128.Analyzers.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BranchCoverageExtraGroupBStaleReferenceAssembliesTests
{
    private static readonly ReferenceAssemblies Net100WithTesting = ReferenceAssemblies.Net.Net100
        .AddPackages([new PackageIdentity("Microsoft.CodeAnalysis.CSharp.CodeFix.Testing", "1.1.3")]);

    [Fact]
    [Trait("Category", "CI")]
    public async Task CodeFix_FallsBackToTheDefaultMinimumVersionWhenPropertiesAreAbsent()
    {
        const string code = """
                            using Microsoft.CodeAnalysis.Testing;
                            class Tests
                            {
                                private static readonly ReferenceAssemblies Assemblies = ReferenceAssemblies.Net.Net80;
                            }
                            """;

        var cancellationToken = TestContext.Current.CancellationToken;
        var references = await Net100WithTesting.ResolveAsync(LanguageNames.CSharp, cancellationToken);

        using var workspace = new AdhocWorkspace();
        var document = workspace.AddProject("TestProject", LanguageNames.CSharp)
            .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            .WithMetadataReferences(references)
            .AddDocument("Test.cs", SourceText.From(code));

        var root = await document.GetSyntaxRootAsync(cancellationToken);
        Assert.NotNull(root);

        var memberAccess = root.DescendantNodes().OfType<MemberAccessExpressionSyntax>()
            .Single(static candidate => candidate.ToString().EndsWith("Net80", System.StringComparison.Ordinal));
        var diagnostic = Diagnostic.Create(StaleReferenceAssembliesAnalyzer.Rule, memberAccess.GetLocation());
        var actions = new List<CodeAction>();
        await new StaleReferenceAssembliesCodeFixProvider().RegisterCodeFixesAsync(
            new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), cancellationToken));

        var action = Assert.Single(actions);
        Assert.Equal("Replace with ReferenceAssemblies.Net.Net100", action.Title);
    }
}
