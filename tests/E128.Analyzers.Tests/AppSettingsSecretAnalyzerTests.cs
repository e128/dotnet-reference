using System;
using System.Collections.Immutable;
using System.Threading;
using System.Threading.Tasks;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class AppSettingsSecretAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public async Task Reports_ForAConnectionStringPassword()
    {
        //lang=json
        const string Json = """{ "ConnectionStrings": { "Db": "Server=x;User Id=a;Password=FAKE-pass" } }""";

        var diagnostic = Assert.Single(await AnalyzeAsync("appsettings.json", Json));

        Assert.Equal("E128284", diagnostic.Id);
        Assert.Equal(
            "\"Server=x;User Id=a;Password=FAKE-pass\"",
            SpanText(Json, diagnostic));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Reports_ForCredentialNamedKeys()
    {
        //lang=json
        const string Json = """
                            {
                              "Jwt": { "Key": "FAKE-KEY-000000" },
                              "Auth": { "ClientSecret": "FAKE-000000" },
                              "Stripe_Api_Key": "FAKE-000000",
                              "Smtp": [ { "Password": "FAKE-000000" } ],
                              "Storage": { "SigningKey": "FAKE-000000", "AccountKey": "FAKE-000000" }
                            }
                            """;

        var diagnostics = await AnalyzeAsync("appsettings.Production.json", Json);

        Assert.Equal(6, diagnostics.Length);
        Assert.All(diagnostics, static diagnostic => Assert.Equal("appsettings.Production.json", diagnostic.Location.GetLineSpan().Path));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Reports_WhenTheJsonCarriesCommentsAndTrailingCommas()
    {
        //lang=json
        const string Json = """
                            {
                              // a comment
                              "Jwt": { "Key": "FAKE-KEY-000000" },
                              /* a block comment */
                            }
                            """;

        var diagnostic = Assert.Single(await AnalyzeAsync("appsettings.json", Json));

        Assert.Equal("E128284", diagnostic.Id);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Silent_ForPlaceholdersAndNonSecrets()
    {
        //lang=json
        const string Json = """
                            {
                              "ConnectionStrings": {
                                "A": "Server=x;Password=<password>",
                                "B": "Server=x;Integrated Security=true",
                                "C": "Server=x;Pwd=${DB_PWD}"
                              },
                              "Jwt": { "Key": "", "Issuer": "https://example.test" },
                              "Auth": { "ClientSecret": "CHANGE_ME", "ApiKey": "your-api-key" },
                              "Cache": { "Key": "orders-by-id" },
                              "Pages": { "ResetPassword": "/account/reset", "ForgotPassword": "Forgot it? Reset here" },
                              "Identity": { "RequireSecret": "true", "SecretName": "db-login", "Secret": null }
                            }
                            """;

        Assert.Empty(await AnalyzeAsync("appsettings.json", Json));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("appsettings.Development.json")]
    [InlineData("other.json")]
    public async Task Silent_ForOtherFiles(string fileName)
    {
        //lang=json
        Assert.Empty(await AnalyzeAsync(fileName, """{ "Password": "FAKE-000000" }"""));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("{ \"Password\": \"")]
    [InlineData("]]} / /* \"")]
    [InlineData("")]
    public async Task Silent_ForBrokenJson(string json)
    {
        Assert.Empty(await AnalyzeAsync("appsettings.json", json));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Silent_WithNoAdditionalFiles()
    {
        var compilation = await CreateCompilationAsync();
        var diagnostics = await compilation
            .WithAnalyzers([new AppSettingsSecretAnalyzer()])
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);

        Assert.Empty(diagnostics);
    }

    private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string fileName, string json)
    {
        var compilation = await CreateCompilationAsync();
        var options = new AnalyzerOptions([new InMemoryAdditionalText(fileName, json)]);

        return await compilation
            .WithAnalyzers([new AppSettingsSecretAnalyzer()], options)
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<CSharpCompilation> CreateCompilationAsync()
    {
        var references = await ReferenceAssemblies.Net.Net100.ResolveAsync(
            LanguageNames.CSharp,
            TestContext.Current.CancellationToken);

        return CSharpCompilation.Create(
            "Probe",
            [CSharpSyntaxTree.ParseText("class C { }", cancellationToken: TestContext.Current.CancellationToken)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    }

    private static string SpanText(string json, Diagnostic diagnostic)
    {
        var span = diagnostic.Location.SourceSpan;
        return json.AsSpan(span.Start, span.Length).ToString();
    }

    private sealed class InMemoryAdditionalText : AdditionalText
    {
        private readonly string content;

        internal InMemoryAdditionalText(string path, string content)
        {
            Path = path;
            this.content = content;
        }

        public override string Path { get; }

        public override SourceText GetText(CancellationToken cancellationToken = default)
        {
            return SourceText.From(content);
        }
    }
}
