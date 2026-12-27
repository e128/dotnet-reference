using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using E128.Analyzers.Performance;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed partial class BranchCoverageExtraCodeFixersDirectTests
{
    [Fact]
    [Trait("Category", "CI")]
    public async Task MinimalApiResultWrapper_NoFix_WhenDiagnosticIsNotOnAnInvocation()
    {
        using var run = await RunAsync<MinimalApiResultWrapperCodeFixProvider>(
            "static class C { static void Run() { } }",
            "Run",
            0,
            3,
            "E128432",
            TestReferences.Net100WithAspNetCore);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task MinimalApiResultWrapper_NoFix_WhenInvocationHasNoArguments()
    {
        const string source = """
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Routing;

            static class Endpoints
            {
                static void Map(IEndpointRouteBuilder app)
                {
                    app.MapGet("/greeting", () => TypedResults.Ok());
                }
            }
            """;
        const string anchor = "TypedResults.Ok()";

        using var run = await RunAsync<MinimalApiResultWrapperCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128432",
            TestReferences.Net100WithAspNetCore);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task MinimalApiResultWrapper_NoFix_WhenInvocationHasNoLambdaAncestor()
    {
        const string source = """
            using Microsoft.AspNetCore.Http;

            static class Endpoints
            {
                static IResult Get() => TypedResults.Ok(new Payload());
            }

            sealed record Payload;
            """;
        const string anchor = "TypedResults.Ok(new Payload())";

        using var run = await RunAsync<MinimalApiResultWrapperCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128432",
            TestReferences.Net100WithAspNetCore);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task MinimalApiResultWrapper_NoFix_WhenLambdaHasABlockBody()
    {
        const string source = """
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Routing;

            static class Endpoints
            {
                static void Map(IEndpointRouteBuilder app)
                {
                    app.MapGet("/greeting", () =>
                    {
                        return TypedResults.Ok(new Payload());
                    });
                }
            }

            sealed record Payload;
            """;
        const string anchor = "TypedResults.Ok(new Payload())";

        using var run = await RunAsync<MinimalApiResultWrapperCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128432",
            TestReferences.Net100WithAspNetCore);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task MinimalApiResultWrapper_NoFix_WhenLambdaBodyIsNotTheInvocation()
    {
        const string source = """
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Routing;

            static class Endpoints
            {
                static void Map(IEndpointRouteBuilder app)
                {
                    app.MapGet("/greeting", (bool flag) =>
                        flag ? TypedResults.Ok(new Payload(true)) : TypedResults.Ok(new Payload(false)));
                }
            }

            sealed record Payload(bool Flag);
            """;
        const string anchor = "TypedResults.Ok(new Payload(true))";

        using var run = await RunAsync<MinimalApiResultWrapperCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128432",
            TestReferences.Net100WithAspNetCore);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task JsonContextHttpOptions_NoFix_WhenDiagnosticIsNotOnMemberAccess()
    {
        using var run = await RunAsync<JsonContextHttpOptionsCodeFixProvider>(
            "static class C { static void Run() { } }",
            "Run",
            0,
            3,
            "E128431",
            TestReferences.Net100WithAspNetCore);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task JsonContextHttpOptions_NoFix_WhenMemberIsNotAProperty()
    {
        const string source = """
            static class C
            {
                public static int Value;
                static void Run() { _ = C.Value; }
            }
            """;
        const string anchor = "C.Value";

        using var run = await RunAsync<JsonContextHttpOptionsCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128431",
            TestReferences.Net100WithAspNetCore);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task JsonContextHttpOptions_NoFix_WhenContextOptionsAreInvalid()
    {
        const string source = """
            #nullable enable
            using System;
            using System.Text.Json;
            using System.Text.Json.Serialization;
            using System.Text.Json.Serialization.Metadata;
            using Microsoft.Extensions.DependencyInjection;

            [JsonSourceGenerationOptions((JsonSerializerDefaults)99)]
            [JsonSerializable(typeof(Payload))]
            partial class AppContext : JsonSerializerContext
            {
                private AppContext() : base(new JsonSerializerOptions()) { }
                public static AppContext Default { get; } = new();
                protected override JsonSerializerOptions? GeneratedSerializerOptions => null;
                public override JsonTypeInfo? GetTypeInfo(Type type) => null;
            }

            sealed record Payload(string Name);

            static class C
            {
                public static void M(IServiceCollection services)
                {
                    services.ConfigureHttpJsonOptions(static options =>
                        options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppContext.Default));
                }
            }
            """;
        const string anchor = "AppContext.Default";

        using var run = await RunAsync<JsonContextHttpOptionsCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128431",
            TestReferences.Net100WithAspNetCore);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task JsonContextHttpOptions_NoFix_WhenGeneralDefaultsAttributeHasNoArgumentList()
    {
        var source = StubContextSource("[JsonSourceGenerationOptions]");
        using var run = await RunStubAsync<JsonContextHttpOptionsCodeFixProvider>(
            source,
            "AppContext.Default",
            "E128431");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task JsonContextHttpOptions_NoFix_WhenGeneralDefaultsAttributeHasNoPositionalArgument()
    {
        var source = StubContextSource("[JsonSourceGenerationOptions(WriteIndented = true)]");
        using var run = await RunStubAsync<JsonContextHttpOptionsCodeFixProvider>(
            source,
            "AppContext.Default",
            "E128431");

        Assert.Empty(run.Actions);
    }

    private static string StubContextSource(string attributeSyntax)
    {
        return $$"""
            #nullable enable
            using System;
            using System.Text.Json;
            using System.Text.Json.Serialization;

            namespace System.Text.Json
            {
                public enum JsonSerializerDefaults { General = 0, Web = 1 }
            }

            namespace System.Text.Json.Serialization
            {
                public enum JsonKnownNamingPolicy { CamelCase = 1 }
                public enum JsonIgnoreCondition { Never = 0 }

                [AttributeUsage(AttributeTargets.Class)]
                public class JsonSourceGenerationOptionsAttribute : Attribute
                {
                    public JsonSourceGenerationOptionsAttribute(
                        JsonSerializerDefaults defaults = JsonSerializerDefaults.General) { }
                    public bool WriteIndented { get; set; }
                }
            }

            {{attributeSyntax}}
            class AppContext
            {
                public static AppContext Default { get; } = new AppContext();
            }

            static class C
            {
                public static AppContext Get() => AppContext.Default;
            }
            """;
    }

    private static async Task<ProviderRun> RunStubAsync<TProvider>(
        string source,
        string anchor,
        string diagnosticId)
        where TProvider : CodeFixProvider, new()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var workspace = new AdhocWorkspace();
        var project = workspace.AddProject("StubProject", LanguageNames.CSharp)
            .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            .WithParseOptions(new CSharpParseOptions(LanguageVersion.Preview))
            .AddMetadataReference(MetadataReference.CreateFromFile(typeof(object).Assembly.Location));
        var document = project.AddDocument("Test.cs", SourceText.From(source));
        var tree = await document.GetSyntaxTreeAsync(cancellationToken);
        Assert.NotNull(tree);
        var anchorStart = source.IndexOf(anchor, StringComparison.Ordinal);
        Assert.True(anchorStart >= 0, "Anchor not found: " + anchor);
        var descriptor = new DiagnosticDescriptor(diagnosticId, "Probe", "Probe", "Probe", DiagnosticSeverity.Warning, true);
        var location = Location.Create(tree, new TextSpan(anchorStart, anchor.Length));
        var diagnostic = Diagnostic.Create(descriptor, location);
        var actions = new List<CodeAction>();
        var context = new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), cancellationToken);
        await new TProvider().RegisterCodeFixesAsync(context);
        return new ProviderRun(workspace, document, actions);
    }
}
