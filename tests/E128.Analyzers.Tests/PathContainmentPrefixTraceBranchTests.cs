using System;
using System.Threading.Tasks;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class PathContainmentPrefixTraceBranchTests
{
    private const string Usings = """
                                  using System;
                                  using System.IO;


                                  """;

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>(Usings + code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_NullContext_Throws()
    {
        var analyzer = new PathContainmentPrefixAnalyzer();

        _ = Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Silent_WhenTheCompilationHasNoPathType()
    {
        var compilation = CSharpCompilation.Create(
            "Probe",
            [CSharpSyntaxTree.ParseText("class C { }", cancellationToken: TestContext.Current.CancellationToken)],
            [],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var diagnostics = await compilation
            .WithAnalyzers([new PathContainmentPrefixAnalyzer()])
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);

        Assert.Empty(diagnostics);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheValueArgumentFollowsANamedComparison()
    {
        return VerifyAsync("""
                           class C
                           {
                               void Run(FileInfo file, string root)
                               {
                                   if ([|file.FullName.StartsWith(comparisonType: StringComparison.Ordinal, value: root)|]) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StopsTracing_WhenTheLocalChainPassesTheDepthLimit()
    {
        return VerifyAsync("""
                           class C
                           {
                               void Run(string input, string root)
                               {
                                   var l0 = Path.GetFullPath(input);
                                   var l1 = l0;
                                   var l2 = l1;
                                   var l3 = l2;
                                   var l4 = l3;
                                   var l5 = l4;
                                   var l6 = l5;
                                   var l7 = l6;
                                   var l8 = l7;
                                   var l9 = l8;
                                   var l10 = l9;
                                   if (l10.StartsWith(root)) { }

                                   var s0 = Path.GetFullPath(input);
                                   var s1 = s0;
                                   if ([|s1.StartsWith(root)|]) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLocalsFeedEachOther()
    {
        return VerifyAsync("""
                           class C
                           {
                               void Run(string root)
                               {
                                   string a = "";
                                   string b = a;
                                   a = b;
                                   if (a.StartsWith(root)) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TracesMembers_ThroughTheirInitializers()
    {
        return VerifyAsync("""
                           class C
                           {
                               private string _plain = "";

                               private string _full = Path.GetFullPath(".");

                               private string Prop { get; } = Path.GetFullPath(".");

                               private string Body => Path.GetFullPath(".");

                               void Run(string root, string[] items)
                               {
                                   foreach (var item in items)
                                   {
                                       if (item.StartsWith(root)) { }
                                   }

                                   if (_plain.StartsWith(root)) { }
                                   if ([|_full.StartsWith(root)|]) { }
                                   if ([|Prop.StartsWith(root)|]) { }
                                   if (Body.StartsWith(root)) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheReceiverOnlyLooksLikeAResolvedPath()
    {
        return VerifyAsync("""
                           static class Util
                           {
                               public static string GetFullPath(string value) => value;
                           }

                           class Named
                           {
                               public string FullName => "";
                           }

                           class C
                           {
                               void Run(string input, string root, Named named, FileInfo file)
                               {
                                   if (Util.GetFullPath(input).StartsWith(root)) { }
                                   if (Path.Combine(input, input).StartsWith(root)) { }
                                   if (named.FullName.StartsWith(root)) { }
                                   if (file.Name.StartsWith(root)) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheReceiverFieldIsDeclaredInAnotherFile()
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>(
            """
            class C
            {
                bool Run(string root) => Store.Cache.StartsWith(root);
            }
            """,
            options: new AnalyzerTestOptions { Sources = ["static class Store { public static string Cache = System.IO.Path.GetFullPath(\".\"); }"] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheRootHasNoSymbolAndNoSeparator()
    {
        return VerifyAsync("""
                           class C
                           {
                               void Run(FileInfo file, string input)
                               {
                                   if ([|file.FullName.StartsWith($"{input}x")|]) { }
                                   if ([|file.FullName.StartsWith("/data")|]) { }
                                   if ([|file.FullName.StartsWith($"")|]) { }
                                   if ([|file.FullName.StartsWith($"{input}{input}")|]) { }
                                   if (file.FullName.StartsWith($"{input}\\")) { }
                                   if (file.FullName.StartsWith($"{input}/")) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheRootIsARangeVariableOrALambdaParameter()
    {
        return VerifyAsync("""
                           using System.Linq;

                           class C
                           {
                               void Run(FileInfo file, string[] roots)
                               {
                                   var hits = from q in roots where [|file.FullName.StartsWith(q)|] select q;
                                   Func<string, bool> test = r => [|file.FullName.StartsWith(r)|];
                               }
                           }
                           """);
    }
}
