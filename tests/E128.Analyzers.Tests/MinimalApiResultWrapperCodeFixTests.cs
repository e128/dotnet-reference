using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class MinimalApiResultWrapperCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<MinimalApiResultWrapperAnalyzer, MinimalApiResultWrapperCodeFixProvider>(
            source,
            fixedCode,
            references: TestReferences.Net100WithAspNetCore,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_UnwrapsTypedResultsOk()
    {
        return VerifyFixAsync(
            """
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Routing;

            static class Endpoints
            {
                public static void Map(IEndpointRouteBuilder app)
                {
                    app.MapGet("/greeting", () => {|E128432:TypedResults.Ok(new Payload("Ada"))|});
                }
            }

            sealed record Payload(string Name);
            """,
            """
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Routing;

            static class Endpoints
            {
                public static void Map(IEndpointRouteBuilder app)
                {
                    app.MapGet("/greeting", () => new Payload("Ada"));
                }
            }

            sealed record Payload(string Name);
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_UnwrapsResultsJson()
    {
        return VerifyFixAsync(
            """
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Routing;

            static class Endpoints
            {
                public static void Map(IEndpointRouteBuilder app)
                {
                    app.MapPost("/greeting", () => {|E128432:Results.Json(new Payload("Ada"))|});
                }
            }

            sealed record Payload(string Name);
            """,
            """
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Routing;

            static class Endpoints
            {
                public static void Map(IEndpointRouteBuilder app)
                {
                    app.MapPost("/greeting", () => new Payload("Ada"));
                }
            }

            sealed record Payload(string Name);
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_UnwrapsResultsOk()
    {
        return VerifyFixAsync(
            """
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Routing;

            static class Endpoints
            {
                public static void Map(IEndpointRouteBuilder app)
                {
                    app.MapPut("/greeting", () => {|E128432:Results.Ok(new Payload("Ada"))|});
                }
            }

            sealed record Payload(string Name);
            """,
            """
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Routing;

            static class Endpoints
            {
                public static void Map(IEndpointRouteBuilder app)
                {
                    app.MapPut("/greeting", () => new Payload("Ada"));
                }
            }

            sealed record Payload(string Name);
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_UnwrapsTypedResultsJson()
    {
        return VerifyFixAsync(
            """
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Routing;

            static class Endpoints
            {
                public static void Map(IEndpointRouteBuilder app)
                {
                    app.MapGet("/greeting", () => {|E128432:TypedResults.Json(new Payload("Ada"))|});
                }
            }

            sealed record Payload(string Name);
            """,
            """
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Routing;

            static class Endpoints
            {
                public static void Map(IEndpointRouteBuilder app)
                {
                    app.MapGet("/greeting", () => new Payload("Ada"));
                }
            }

            sealed record Payload(string Name);
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenValueIsString()
    {
        return CodeFixTestRunner.NoFixAsync<MinimalApiResultWrapperAnalyzer, MinimalApiResultWrapperCodeFixProvider>(
            """
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Routing;

            static class Endpoints
            {
                public static void Map(IEndpointRouteBuilder app)
                {
                    app.MapGet("/greeting", () => TypedResults.Ok("hello"));
                }
            }
            """,
            references: TestReferences.Net100WithAspNetCore);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenWrapperPassesStatusCode()
    {
        return CodeFixTestRunner.NoFixAsync<MinimalApiResultWrapperAnalyzer, MinimalApiResultWrapperCodeFixProvider>(
            """
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Routing;

            static class Endpoints
            {
                public static void Map(IEndpointRouteBuilder app)
                {
                    app.MapPost("/greeting", () => Results.Json(new Payload("Ada"), statusCode: 201));
                }
            }

            sealed record Payload(string Name);
            """,
            references: TestReferences.Net100WithAspNetCore);
    }
}
