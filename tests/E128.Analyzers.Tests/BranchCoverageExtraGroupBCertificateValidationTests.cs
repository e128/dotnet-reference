using System.Collections.Generic;
using System.Threading.Tasks;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BranchCoverageExtraGroupBCertificateValidationTests
{
    private static readonly DiagnosticDescriptor Rule = new(
        "E128156",
        "HttpClient certificate validation accepts every certificate",
        "Certificate validation accepts every certificate",
        "E128-Security",
        DiagnosticSeverity.Error,
        true);

    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<HttpClientCertificateBypassAnalyzer, CertificateValidationBypassCodeFixProvider>(
            source,
            fixedCode,
            options: CodeFixTestRunner.StrictWarnings);
    }

    private static Task VerifyNoFixAsync(string code)
    {
        return CodeFixTestRunner.NoFixAsync<HttpClientCertificateBypassAnalyzer, CertificateValidationBypassCodeFixProvider>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheAssignmentIsAnExpressionValue()
    {
        return VerifyNoFixAsync("""
                                using System.Net.Http;
                                class C
                                {
                                    HttpClient M()
                                    {
                                        var handler = new HttpClientHandler();
                                        object callback = {|E128156:handler.ServerCertificateCustomValidationCallback = (_, _, _, _) => true|};
                                        _ = callback;
                                        return new HttpClient(handler);
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_RemovesOneOfTwoInitializerAssignments()
    {
        return VerifyFixAsync(
            """
            using System.Net;
            using System.Net.Http;
            class C
            {
                HttpClient M()
                {
                    var handler = new HttpClientHandler
                    {
                        {|E128156:ServerCertificateCustomValidationCallback = (_, _, _, _) => true|},
                        AutomaticDecompression = DecompressionMethods.GZip
                    };

                    return new HttpClient(handler);
                }
            }
            """,
            """
            using System.Net;
            using System.Net.Http;
            class C
            {
                HttpClient M()
                {
                    var handler = new HttpClientHandler
                    {
                        AutomaticDecompression = DecompressionMethods.GZip
                    };

                    return new HttpClient(handler);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_RemovesTheOnlyInitializerAssignmentOnAnImplicitCreation()
    {
        return VerifyFixAsync(
            """
            using System.Net.Http;
            class C
            {
                HttpClient M()
                {
                    HttpClientHandler handler = new()
                    {
                        {|E128156:ServerCertificateCustomValidationCallback = (_, _, _, _) => true|}
                    };

                    return new HttpClient(handler);
                }
            }
            """,
            """
            using System.Net.Http;
            class C
            {
                HttpClient M()
                {
                    HttpClientHandler handler = new();

                    return new HttpClient(handler);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenCreationHasNoArguments()
    {
        var actions = await CountActionsAsync(
            """
            using System.Net.Http;
            class C
            {
                object M()
                {
                    return new HttpClientHandler();
                }
            }
            """,
            "new HttpClientHandler()");

        Assert.Equal(0, actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenSslStreamCreationIsIncomplete()
    {
        var actions = await CountActionsAsync(
            """
            using System.Net.Security;
            class C
            {
                object M()
                {
                    return new SslStream();
                }
            }
            """,
            "new SslStream()");

        Assert.Equal(0, actions);
    }

    private static async Task<int> CountActionsAsync(string source, string anchor)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var references = await ReferenceAssemblies.Net.Net100.ResolveAsync(LanguageNames.CSharp, cancellationToken);

        using var workspace = new AdhocWorkspace();
        var document = workspace.AddProject("TestProject", LanguageNames.CSharp)
            .WithCompilationOptions(new Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            .WithMetadataReferences(references)
            .AddDocument("Test.cs", SourceText.From(source));

        var root = await document.GetSyntaxRootAsync(cancellationToken);
        Assert.NotNull(root);

        var start = source.IndexOf(anchor, System.StringComparison.Ordinal);
        var location = Location.Create(root.SyntaxTree, new TextSpan(start, anchor.Length));
        var node = root.FindNode(location.SourceSpan);
        _ = Assert.IsType<BaseObjectCreationExpressionSyntax>(node, exactMatch: false);

        var diagnostic = Diagnostic.Create(Rule, location);
        var actions = new List<CodeAction>();
        await new CertificateValidationBypassCodeFixProvider().RegisterCodeFixesAsync(
            new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), cancellationToken));

        return actions.Count;
    }
}
