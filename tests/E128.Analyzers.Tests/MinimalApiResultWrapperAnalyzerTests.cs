using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class MinimalApiResultWrapperAnalyzerTests
{
    private static readonly AnalyzerTestOptions Options = new() { References = TestReferences.Net100WithAspNetCore };

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenHandlerWrapsTypedResultsOk()
    {
        return AnalyzerTestRunner.VerifyAsync<MinimalApiResultWrapperAnalyzer>("""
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
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenHandlerWrapsResultsJson()
    {
        return AnalyzerTestRunner.VerifyAsync<MinimalApiResultWrapperAnalyzer>("""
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
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenHandlerWrapsResultsOk()
    {
        return AnalyzerTestRunner.VerifyAsync<MinimalApiResultWrapperAnalyzer>("""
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
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenHandlerWrapsTypedResultsJson()
    {
        return AnalyzerTestRunner.VerifyAsync<MinimalApiResultWrapperAnalyzer>("""
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Routing;

            static class Endpoints
            {
                public static void Map(IEndpointRouteBuilder app)
                {
                    app.MapMethods("/greeting", new[] { "GET" }, () => {|E128432:TypedResults.Json(new Payload("Ada"))|});
                }
            }

            sealed record Payload(string Name);
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenGenericCallMatchesTheValueType()
    {
        return AnalyzerTestRunner.VerifyAsync<MinimalApiResultWrapperAnalyzer>("""
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Routing;

            static class Endpoints
            {
                public static void Map(IEndpointRouteBuilder app)
                {
                    app.MapGet("/greeting", () => {|E128432:TypedResults.Ok<Payload>(new Payload("Ada"))|});
                }
            }

            sealed record Payload(string Name);
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenHandlerLambdaIsParenthesized()
    {
        return AnalyzerTestRunner.VerifyAsync<MinimalApiResultWrapperAnalyzer>("""
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Routing;

            static class Endpoints
            {
                public static void Map(IEndpointRouteBuilder app)
                {
                    app.MapDelete("/greeting/{id}", (int id) => {|E128432:TypedResults.Ok(new Payload(id.ToString()))|});
                }
            }

            sealed record Payload(string Name);
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenValueIsString()
    {
        return AnalyzerTestRunner.VerifyAsync<MinimalApiResultWrapperAnalyzer>("""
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
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenWrapperPassesStatusCode()
    {
        return AnalyzerTestRunner.VerifyAsync<MinimalApiResultWrapperAnalyzer>("""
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
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLambdaDeclaresReturnType()
    {
        return AnalyzerTestRunner.VerifyAsync<MinimalApiResultWrapperAnalyzer>("""
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Http.HttpResults;
            using Microsoft.AspNetCore.Routing;

            static class Endpoints
            {
                public static void Map(IEndpointRouteBuilder app)
                {
                    app.MapGet("/greeting", static Ok<Payload> () => TypedResults.Ok(new Payload("Ada")));
                }
            }

            sealed record Payload(string Name);
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenHandlerHasBlockBody()
    {
        return AnalyzerTestRunner.VerifyAsync<MinimalApiResultWrapperAnalyzer>("""
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Routing;

            static class Endpoints
            {
                public static void Map(IEndpointRouteBuilder app)
                {
                    app.MapGet("/greeting", () =>
                    {
                        return TypedResults.Ok(new Payload("Ada"));
                    });
                }
            }

            sealed record Payload(string Name);
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenHandlerIsMethodGroup()
    {
        return AnalyzerTestRunner.VerifyAsync<MinimalApiResultWrapperAnalyzer>("""
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Http.HttpResults;
            using Microsoft.AspNetCore.Routing;

            static class Endpoints
            {
                public static void Map(IEndpointRouteBuilder app)
                {
                    app.MapGet("/greeting", GetGreeting);
                }

                private static Ok<Payload> GetGreeting() => TypedResults.Ok(new Payload("Ada"));
            }

            sealed record Payload(string Name);
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTypedResultsOkHasNoArgument()
    {
        return AnalyzerTestRunner.VerifyAsync<MinimalApiResultWrapperAnalyzer>("""
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Routing;

            static class Endpoints
            {
                public static void Map(IEndpointRouteBuilder app)
                {
                    app.MapGet("/empty", () => TypedResults.Ok());
                }
            }
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenValueIsNull()
    {
        return AnalyzerTestRunner.VerifyAsync<MinimalApiResultWrapperAnalyzer>("""
            #nullable enable
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Routing;

            static class Endpoints
            {
                public static void Map(IEndpointRouteBuilder app)
                {
                    app.MapGet("/greeting", () => TypedResults.Ok<Payload?>(null));
                }
            }

            sealed record Payload(string Name);
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenValueIsNullable()
    {
        return AnalyzerTestRunner.VerifyAsync<MinimalApiResultWrapperAnalyzer>("""
            #nullable enable
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Routing;

            static class Endpoints
            {
                public static void Map(IEndpointRouteBuilder app)
                {
                    Payload? payload = null;
                    app.MapGet("/greeting", () => TypedResults.Ok(payload));
                }
            }

            sealed record Payload(string Name);
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenValueRequiresTargetTyping()
    {
        return AnalyzerTestRunner.VerifyAsync<MinimalApiResultWrapperAnalyzer>("""
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Routing;

            static class Endpoints
            {
                public static void Map(IEndpointRouteBuilder app)
                {
                    app.MapGet("/greeting", () => TypedResults.Ok<Payload>(new("Ada")));
                }
            }

            sealed record Payload(string Name);
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenGenericTypeArgumentDiffersFromValueType()
    {
        return AnalyzerTestRunner.VerifyAsync<MinimalApiResultWrapperAnalyzer>("""
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Routing;

            static class Endpoints
            {
                public static void Map(IEndpointRouteBuilder app)
                {
                    app.MapGet("/greeting", () => TypedResults.Ok<object>(new Payload("Ada")));
                }
            }

            sealed record Payload(string Name);
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenValueIsObjectTyped()
    {
        return AnalyzerTestRunner.VerifyAsync<MinimalApiResultWrapperAnalyzer>("""
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Routing;

            static class Endpoints
            {
                public static void Map(IEndpointRouteBuilder app)
                {
                    object payload = new Payload("Ada");
                    app.MapGet("/greeting", () => TypedResults.Ok(payload));
                }
            }

            sealed record Payload(string Name);
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenValueIsTask()
    {
        return AnalyzerTestRunner.VerifyAsync<MinimalApiResultWrapperAnalyzer>("""
            using System.Threading.Tasks;
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Routing;

            static class Endpoints
            {
                public static void Map(IEndpointRouteBuilder app)
                {
                    Task<Payload> payload = Task.FromResult(new Payload("Ada"));
                    app.MapGet("/greeting", () => TypedResults.Ok(payload));
                }
            }

            sealed record Payload(string Name);
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAsyncLambdaReturnsWrapper()
    {
        return AnalyzerTestRunner.VerifyAsync<MinimalApiResultWrapperAnalyzer>("""
            using System.Threading.Tasks;
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Routing;

            static class Endpoints
            {
                public static void Map(IEndpointRouteBuilder app)
                {
                    app.MapGet("/greeting", async () =>
                    {
                        await Task.Yield();
                        return TypedResults.Ok(new Payload("Ada"));
                    });
                }
            }

            sealed record Payload(string Name);
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenReceiverIsNotMinimalApiMap()
    {
        return AnalyzerTestRunner.VerifyAsync<MinimalApiResultWrapperAnalyzer>("""
            using Microsoft.AspNetCore.Http;

            static class Custom
            {
                public static void MapGet(string pattern, System.Delegate handler) { }
            }

            static class Endpoints
            {
                public static void Map()
                {
                    Custom.MapGet("/greeting", () => TypedResults.Ok(new Payload("Ada")));
                }
            }

            sealed record Payload(string Name);
            """, options: Options);
    }
}
