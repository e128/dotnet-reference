using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class HttpClientResponseHeadersReadE128CodeFixTests
{
    private static readonly DiagnosticDescriptor Descriptor = new(
        "E128010",
        "HttpClient call missing HttpCompletionOption.ResponseHeadersRead",
        "message",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<HttpClientResponseHeadersReadAnalyzer, HttpClientResponseHeadersReadCodeFixProvider>(source, fixedCode);
    }

    private static async Task<int> CountOfferedActionsAsync(string source)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var references = await ReferenceAssemblies.Net.Net100.ResolveAsync(LanguageNames.CSharp, cancellationToken);

        using var workspace = new AdhocWorkspace();
        var project = workspace.AddProject("TestProject", LanguageNames.CSharp)
            .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            .WithMetadataReferences(references);
        var document = project.AddDocument("Test.cs", SourceText.From(source));

        var root = await document.GetSyntaxRootAsync(cancellationToken);
        Assert.NotNull(root);
        var invocation = Assert.Single(root.DescendantNodes().OfType<InvocationExpressionSyntax>());
        var diagnostic = Diagnostic.Create(Descriptor, invocation.Expression.GetLocation());

        return await RegisterAsync(document, diagnostic, cancellationToken);
    }

    private static async Task<int> CountOfferedActionsWithoutCompletionOptionAsync(string source)
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        using var workspace = new AdhocWorkspace();
        var project = workspace.AddProject("TestProject", LanguageNames.CSharp)
            .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            .WithMetadataReferences([MetadataReference.CreateFromFile(typeof(object).Assembly.Location)]);
        var document = project.AddDocument("Test.cs", SourceText.From(source));

        var root = await document.GetSyntaxRootAsync(cancellationToken);
        Assert.NotNull(root);
        var invocation = Assert.Single(root.DescendantNodes().OfType<InvocationExpressionSyntax>());
        var diagnostic = Diagnostic.Create(Descriptor, invocation.GetLocation());

        return await RegisterAsync(document, diagnostic, cancellationToken);
    }

    private static async Task<int> RegisterAsync(Document document, Diagnostic diagnostic, CancellationToken cancellationToken)
    {
        var actions = new List<CodeAction>();
        var context = new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), cancellationToken);
        await new HttpClientResponseHeadersReadCodeFixProvider().RegisterCodeFixesAsync(context);

        return actions.Count;
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_InsertsResponseHeadersRead_ForGetAsyncCall()
    {
        return VerifyFixAsync(
            """
            using System.Net.Http;
            using System.Threading;
            using System.Threading.Tasks;
            class C
            {
                async Task M(HttpClient client, CancellationToken ct)
                {
                    var response = await {|E128010:client.GetAsync("https://example.com", ct)|};
                }
            }
            """,
            """
            using System.Net.Http;
            using System.Threading;
            using System.Threading.Tasks;
            class C
            {
                async Task M(HttpClient client, CancellationToken ct)
                {
                    var response = await client.GetAsync("https://example.com", HttpCompletionOption.ResponseHeadersRead, ct);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_InsertsResponseHeadersRead_ForSendAsyncCall()
    {
        return VerifyFixAsync(
            """
            using System.Net.Http;
            using System.Threading;
            using System.Threading.Tasks;
            class C
            {
                async Task M(HttpClient client, CancellationToken ct)
                {
                    var request = new HttpRequestMessage(HttpMethod.Get, "https://example.com");
                    var response = await {|E128010:client.SendAsync(request, ct)|};
                }
            }
            """,
            """
            using System.Net.Http;
            using System.Threading;
            using System.Threading.Tasks;
            class C
            {
                async Task M(HttpClient client, CancellationToken ct)
                {
                    var request = new HttpRequestMessage(HttpMethod.Get, "https://example.com");
                    var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Fix_IsNotOffered_WhenTheDiagnosticDoesNotCoverAnInvocation()
    {
        Assert.Equal(
            0,
            await CountOfferedActionsAsync(
                """
                using System.Net.Http;
                using System.Threading.Tasks;
                class C
                {
                    async Task M(HttpClient client)
                    {
                        await client.GetAsync("https://example.com");
                    }
                }
                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Fix_IsNotOffered_WhenTheCompletionOptionTypeIsMissing()
    {
        Assert.Equal(
            0,
            await CountOfferedActionsWithoutCompletionOptionAsync(
                """
                namespace System.Net.Http
                {
                    public sealed class HttpClient
                    {
                        public System.Threading.Tasks.Task GetAsync(string requestUri)
                        {
                            return null;
                        }
                    }
                }
                class C
                {
                    void M(System.Net.Http.HttpClient client)
                    {
                        client.GetAsync("https://example.com");
                    }
                }
                """));
    }
}
