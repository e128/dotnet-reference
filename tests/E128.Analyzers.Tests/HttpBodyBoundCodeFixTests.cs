using System.Threading.Tasks;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class HttpBodyBoundCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<HttpBodyReadWithoutSizeBoundAnalyzer, HttpBodyBoundCodeFixProvider>(
            source,
            fixedCode,
            options: CodeFixTestRunner.StrictWarnings);
    }

    private static Task VerifyNoFixAsync(string code)
    {
        return CodeFixTestRunner.NoFixAsync<HttpBodyReadWithoutSizeBoundAnalyzer, HttpBodyBoundCodeFixProvider>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_InsertsTheBoundBeforeTheExpressionStatement()
    {
        return VerifyFixAsync(
            """
            using System.Net.Http;
            using System.Threading.Tasks;

            class C
            {
                async Task M(HttpResponseMessage response)
                {
                    _ = await {|E128227:response.Content.ReadAsStringAsync()|};
                }
            }
            """,
            """
            using System.Net.Http;
            using System.Threading.Tasks;

            class C
            {
                async Task M(HttpResponseMessage response)
                {
                    await response.Content.LoadIntoBufferAsync(134_217_728);
                    _ = await response.Content.ReadAsStringAsync();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_UsesTheConfiguredBodyCap()
    {
        return CodeFixTestRunner.RunAsync<HttpBodyReadWithoutSizeBoundAnalyzer, HttpBodyBoundCodeFixProvider>(
            """
            using System.Net.Http;
            using System.Threading.Tasks;

            class C
            {
                async Task M(HttpResponseMessage response)
                {
                    _ = await {|E128227:response.Content.ReadAsStringAsync()|};
                }
            }
            """,
            """
            using System.Net.Http;
            using System.Threading.Tasks;

            class C
            {
                async Task M(HttpResponseMessage response)
                {
                    await response.Content.LoadIntoBufferAsync(4_096);
                    _ = await response.Content.ReadAsStringAsync();
                }
            }
            """,
            options: new CodeFixTestOptions
            {
                CompilerDiagnostics = CompilerDiagnostics.Warnings,
                AnalyzerConfig = ("/.editorconfig", "is_global = true\ne128_http_body_max_bytes = 4096"),
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_InsertsTheBoundBeforeTheReturnStatement()
    {
        return VerifyFixAsync(
            """
            using System.Net.Http;
            using System.Threading.Tasks;

            class C
            {
                async Task<string> M(HttpResponseMessage response)
                {
                    return await {|E128227:response.Content.ReadAsStringAsync()|};
                }
            }
            """,
            """
            using System.Net.Http;
            using System.Threading.Tasks;

            class C
            {
                async Task<string> M(HttpResponseMessage response)
                {
                    await response.Content.LoadIntoBufferAsync(134_217_728);
                    return await response.Content.ReadAsStringAsync();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheReadSitsInABracelessIfBody()
    {
        return VerifyNoFixAsync("""
                                using System.Net.Http;
                                using System.Threading.Tasks;

                                class C
                                {
                                    async Task M(HttpResponseMessage response, bool ok)
                                    {
                                        if (ok)
                                            _ = await {|E128227:response.Content.ReadAsStringAsync()|};
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheReadIsNotAwaited()
    {
        return VerifyNoFixAsync("""
                                using System.Net.Http;
                                using System.Threading.Tasks;

                                class C
                                {
                                    void M(HttpResponseMessage response)
                                    {
                                        var task = {|E128227:response.Content.ReadAsStringAsync()|};
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheReadSitsInAFieldInitializer()
    {
        return VerifyNoFixAsync("""
                                using System.IO;
                                using System.Net.Http;
                                using System.Threading.Tasks;

                                class C
                                {
                                    private static readonly HttpContent content =
                                        new StreamContent(new MemoryStream(new byte[1]));

                                    private readonly Task<string> body = {|E128227:content.ReadAsStringAsync()|};
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenARootNameIsNotDerivable()
    {
        return VerifyNoFixAsync("""
                                using System.Net.Http;
                                using System.Threading.Tasks;

                                class C
                                {
                                    async Task M()
                                    {
                                        _ = await {|E128227:GetResponse().Content.ReadAsStringAsync()|};
                                    }

                                    HttpResponseMessage GetResponse() => new();
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenANullSafeContentLengthGuardAlreadyBoundsTheRead()
    {
        return VerifyNoFixAsync("""
                                using System;
                                using System.Net.Http;
                                using System.Threading.Tasks;

                                class C
                                {
                                    async Task M(HttpResponseMessage response)
                                    {
                                        if (response.Content.Headers.ContentLength is not > 4096)
                                        {
                                            throw new InvalidOperationException();
                                        }

                                        _ = await response.Content.ReadAsStringAsync();
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task HttpBodyBoundCodeFix_OffersNoFix_WhenTheReadIsOnHttpClient()
    {
        return VerifyNoFixAsync("""
                                using System.Net.Http;
                                using System.Threading.Tasks;

                                class C
                                {
                                    async Task M(HttpClient client, string url)
                                    {
                                        _ = await {|E128227:client.GetStringAsync(url)|};
                                    }
                                }
                                """);
    }
}
