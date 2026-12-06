using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class InsecureCookieBuilderAnalyzerTests
{
    private static readonly AnalyzerTestOptions Options = new() { Sources = [TestStubs.CookieBuilderSurface] };

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<InsecureCookieBuilderAnalyzer>(
            "using Microsoft.AspNetCore.Http;\n\n" + code,
            options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenHttpOnlyIsFalse()
    {
        return VerifyAsync("""
                           class Setup
                           {
                               void Configure(CookieBuilder cookie)
                               {
                                   {|E128283:cookie.HttpOnly = false|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSecurePolicyIsNone()
    {
        return VerifyAsync("""
                           class Setup
                           {
                               void Configure(CookieBuilder cookie)
                               {
                                   {|E128283:cookie.SecurePolicy = CookieSecurePolicy.None|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnObjectInitializerWeakensTheCookie()
    {
        return VerifyAsync("""
                           class Setup
                           {
                               CookieBuilder Create()
                               {
                                   return new CookieBuilder
                                   {
                                       Name = "auth",
                                       {|E128283:HttpOnly = false|},
                                       {|E128283:SecurePolicy = CookieSecurePolicy.None|}
                                   };
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAParameterInitializesTheCookie()
    {
        return VerifyAsync("""
                           class Setup
                           {
                               void Configure(CookieBuilder cookie)
                               {
                                   cookie.HttpOnly = true;
                                   {|E128283:cookie.HttpOnly = false|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCookieUsesTheSafeValues()
    {
        return VerifyAsync("""
                           class Setup
                           {
                               void Configure(CookieBuilder cookie)
                               {
                                   cookie.HttpOnly = true;
                                   cookie.SecurePolicy = CookieSecurePolicy.Always;
                                   cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForAValueThatIsNotConstant()
    {
        return VerifyAsync("""
                           class Setup
                           {
                               void Configure(CookieBuilder cookie, bool httpOnly, CookieSecurePolicy policy)
                               {
                                   cookie.HttpOnly = httpOnly;
                                   cookie.SecurePolicy = policy;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForPlainResponseCookieOptions()
    {
        return VerifyAsync("""
                           class Setup
                           {
                               CookieOptions Create()
                               {
                                   return new CookieOptions { HttpOnly = false };
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForAnUnrelatedTypeWithTheSamePropertyNames()
    {
        return VerifyAsync("""
                           enum CookieSecurePolicy
                           {
                               None,
                               Always
                           }

                           class MyCookie
                           {
                               public bool HttpOnly { get; set; }
                               public CookieSecurePolicy SecurePolicy { get; set; }
                           }

                           class Setup
                           {
                               void Configure(MyCookie cookie)
                               {
                                   cookie.HttpOnly = false;
                                   cookie.SecurePolicy = CookieSecurePolicy.None;
                               }
                           }
                           """);
    }
}
