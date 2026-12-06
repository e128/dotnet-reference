using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class InsecureCookieBuilderCodeFixTests
{
    private static readonly CodeFixTestOptions Options = new() { Sources = [TestStubs.CookieBuilderSurface] };

    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<InsecureCookieBuilderAnalyzer, InsecureCookieBuilderCodeFixProvider>(
            "using Microsoft.AspNetCore.Http;\n\n" + source,
            "using Microsoft.AspNetCore.Http;\n\n" + fixedCode,
            options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SetsHttpOnlyToTrue()
    {
        return VerifyFixAsync(
            """
            class Setup
            {
                void Configure(CookieBuilder cookie)
                {
                    {|E128283:cookie.HttpOnly = false|};
                }
            }
            """,
            """
            class Setup
            {
                void Configure(CookieBuilder cookie)
                {
                    cookie.HttpOnly = true;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SetsSecurePolicyToAlways()
    {
        return VerifyFixAsync(
            """
            class Setup
            {
                void Configure(CookieBuilder cookie)
                {
                    {|E128283:cookie.SecurePolicy = CookieSecurePolicy.None|};
                }
            }
            """,
            """
            class Setup
            {
                void Configure(CookieBuilder cookie)
                {
                    cookie.SecurePolicy = CookieSecurePolicy.Always;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FixesAnObjectInitializerMember()
    {
        return VerifyFixAsync(
            """
            class Setup
            {
                CookieBuilder Create()
                {
                    return new CookieBuilder { {|E128283:HttpOnly = false|} };
                }
            }
            """,
            """
            class Setup
            {
                CookieBuilder Create()
                {
                    return new CookieBuilder { HttpOnly = true };
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FixesBothMembers()
    {
        return VerifyFixAsync(
            """
            class Setup
            {
                CookieBuilder Create()
                {
                    return new CookieBuilder
                    {
                        {|E128283:HttpOnly = false|},
                        {|E128283:SecurePolicy = CookieSecurePolicy.None|}
                    };
                }
            }
            """,
            """
            class Setup
            {
                CookieBuilder Create()
                {
                    return new CookieBuilder
                    {
                        HttpOnly = true,
                        SecurePolicy = CookieSecurePolicy.Always
                    };
                }
            }
            """);
    }
}
