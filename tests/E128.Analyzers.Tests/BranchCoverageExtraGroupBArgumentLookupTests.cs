using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BranchCoverageExtraGroupBArgumentLookupTests
{
    [Fact]
    [Trait("Category", "CI")]
    public async Task AtAndNamed_ReturnNullWhenNoArgumentMatches()
    {
        const string source = """
                              class C
                              {
                                  void M(int a, int b)
                                  {
                                  }

                                  void N()
                                  {
                                      M(1, 2);
                                      M(b: 2, a: 1);
                                  }
                              }
                              """;

        var cancellationToken = TestContext.Current.CancellationToken;
        var references = await ReferenceAssemblies.Net.Net100.ResolveAsync(LanguageNames.CSharp, cancellationToken);
        var tree = CSharpSyntaxTree.ParseText(source, cancellationToken: cancellationToken);
        var compilation = CSharpCompilation.Create(
            "Test",
            [tree],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var model = compilation.GetSemanticModel(tree);
        var root = await tree.GetRootAsync(cancellationToken);
        var invocations = root.DescendantNodes().OfType<InvocationExpressionSyntax>().ToArray();
        Assert.Equal(2, invocations.Length);

        var positional = Assert.IsType<IInvocationOperation>(
            model.GetOperation(invocations[0], cancellationToken),
            exactMatch: false);
        Assert.NotNull(ArgumentLookup.At(positional.Arguments, 0));
        Assert.Null(ArgumentLookup.At(positional.Arguments, 5));
        Assert.NotNull(ArgumentLookup.Named(positional.Arguments, "a"));
        Assert.Null(ArgumentLookup.Named(positional.Arguments, "missing"));

        var named = Assert.IsType<IInvocationOperation>(
            model.GetOperation(invocations[1], cancellationToken),
            exactMatch: false);
        Assert.NotNull(ArgumentLookup.At(named.Arguments, 0));
        Assert.NotNull(ArgumentLookup.Named(named.Arguments, "b"));
        Assert.Null(ArgumentLookup.Named(named.Arguments, "a2"));
    }
}
