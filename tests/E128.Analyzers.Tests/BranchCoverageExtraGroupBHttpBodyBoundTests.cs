using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BranchCoverageExtraGroupBHttpBodyBoundTests
{
    private static Task VerifyNoFixAsync(string code)
    {
        return CodeFixTestRunner.NoFixAsync<HttpBodyReadWithoutSizeBoundAnalyzer, HttpBodyBoundCodeFixProvider>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAwaitedReadSitsInAnExpressionBodiedMethod()
    {
        return VerifyNoFixAsync("""
                                using System.Net.Http;
                                using System.Threading.Tasks;

                                class C
                                {
                                    async Task<string> M(HttpResponseMessage response) =>
                                        await {|E128227:response.Content.ReadAsStringAsync()|};
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAwaitedReadSitsInAnExpressionBodiedLambda()
    {
        return VerifyNoFixAsync("""
                                using System;
                                using System.Net.Http;
                                using System.Threading.Tasks;

                                class C
                                {
                                    void M(HttpResponseMessage response)
                                    {
                                        Func<Task<string>> read =
                                            async () => await {|E128227:response.Content.ReadAsStringAsync()|};
                                        _ = read;
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAwaitedReadIsAssignedToAVariable()
    {
        return VerifyNoFixAsync("""
                                using System.Net.Http;
                                using System.Threading.Tasks;

                                class C
                                {
                                    async Task M(HttpResponseMessage response)
                                    {
                                        var body = await {|E128227:response.Content.ReadAsStringAsync()|};
                                        _ = body;
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenUnawaitedReadIsAnExpressionStatement()
    {
        return VerifyNoFixAsync("""
                                using System.Net.Http;

                                class C
                                {
                                    void M(HttpResponseMessage response)
                                    {
                                        {|E128227:response.Content.ReadAsStringAsync()|};
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenUnawaitedReadSitsInAnExpressionBodiedMethod()
    {
        return VerifyNoFixAsync("""
                                using System.Net.Http;
                                using System.Threading.Tasks;

                                class C
                                {
                                    Task<string> M(HttpResponseMessage response) =>
                                        {|E128227:response.Content.ReadAsStringAsync()|};
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenUnawaitedReadSitsInALambda()
    {
        return VerifyNoFixAsync("""
                                using System;
                                using System.Net.Http;
                                using System.Threading.Tasks;

                                class C
                                {
                                    void M(HttpResponseMessage response)
                                    {
                                        Func<Task<string>> read =
                                            () => {|E128227:response.Content.ReadAsStringAsync()|};
                                        _ = read;
                                    }
                                }
                                """);
    }

}
