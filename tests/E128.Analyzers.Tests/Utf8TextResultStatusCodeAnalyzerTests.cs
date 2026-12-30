using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class Utf8TextResultStatusCodeAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<Utf8TextResultStatusCodeAnalyzer>(
            code,
            options: new AnalyzerTestOptions { References = TestReferences.Net100WithAspNetCore });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ResultsText_PositionalStatus200_Reports()
    {
        return VerifyAsync("""
            using Microsoft.AspNetCore.Http;

            static class Endpoints
            {
                static IResult Get() => Results.Text("ok"u8, "text/plain", {|E128473:200|});
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TypedResultsText_NamedStatusConstant_Reports()
    {
        return VerifyAsync("""
            using Microsoft.AspNetCore.Http;

            static class Endpoints
            {
                static IResult Get(byte[] payload) =>
                    TypedResults.Text(payload, statusCode: {|E128473:StatusCodes.Status200OK|}, contentType: "text/plain");
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task OtherStatusCode_IsSilent()
    {
        return VerifyAsync("""
                           using Microsoft.AspNetCore.Http;

                           static class Endpoints
                           {
                               static IResult Created() => Results.Text("ok"u8, "text/plain", 201);
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoStatusCode_IsSilent()
    {
        return VerifyAsync("""
                           using Microsoft.AspNetCore.Http;

                           static class Endpoints
                           {
                               static IResult Get() => Results.Text("ok"u8, "text/plain");
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NonConstantStatusCode_IsSilent()
    {
        return VerifyAsync("""
                           using Microsoft.AspNetCore.Http;

                           static class Endpoints
                           {
                               static IResult Get(int status) => Results.Text("ok"u8, "text/plain", status);
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StringOverload_IsSilent()
    {
        return VerifyAsync("""
                           using Microsoft.AspNetCore.Http;

                           static class Endpoints
                           {
                               static IResult Get() => Results.Text("ok", "text/plain", null, 200);
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StatusCodeWrittenInSameBody_IsSilent()
    {
        return VerifyAsync("""
                           using Microsoft.AspNetCore.Http;

                           static class Endpoints
                           {
                               static IResult Get(HttpContext context)
                               {
                                   context.Response.StatusCode = 202;
                                   return Results.Text("ok"u8, "text/plain", 200);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UserDefinedText_IsSilent()
    {
        return VerifyAsync("""
                           #nullable enable
                           using System;

                           static class Results
                           {
                               public static object Text(ReadOnlySpan<byte> content, string? contentType = null, int? statusCode = null) => new();
                           }

                           static class Endpoints
                           {
                               static object Get() => Results.Text("ok"u8, "text/plain", 200);
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoAspNetCoreReference_IsSilent()
    {
        return AnalyzerTestRunner.VerifyAsync<Utf8TextResultStatusCodeAnalyzer>("""
            using System;

            static class Results
            {
                public static object Text(ReadOnlySpan<byte> content, string contentType = null, int? statusCode = null) => new object();
            }

            static class Endpoints
            {
                static object Get() => Results.Text("ok"u8, "text/plain", 200);
            }
            """);
    }
}
