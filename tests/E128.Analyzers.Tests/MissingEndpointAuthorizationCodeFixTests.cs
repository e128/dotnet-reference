using System.Collections.Immutable;
using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class MissingEndpointAuthorizationCodeFixTests
{
    private static readonly ImmutableArray<string> Sources = [TestStubs.AspNetCoreAuthorization];

    private static Task VerifyFixAsync(string source, string fixedCode, int actionIndex)
    {
        return CodeFixTestRunner.RunAsync<MissingEndpointAuthorizationAnalyzer, MissingEndpointAuthorizationCodeFixProvider>(
            source,
            fixedCode,
            options: new CodeFixTestOptions
            {
                Sources = Sources,
                CodeActionIndex = actionIndex
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AddsAuthorizeToTheAction()
    {
        return VerifyFixAsync(
            """
            using Microsoft.AspNetCore.Mvc;

            public class OrdersController : ControllerBase
            {
                public IActionResult {|E128281:List|}() => Ok();
            }
            """,
            """
            using Microsoft.AspNetCore.Authorization;
            using Microsoft.AspNetCore.Mvc;

            public class OrdersController : ControllerBase
            {
                [Authorize]
                public IActionResult List() => Ok();
            }
            """,
            0);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AddsAuthorizeToTheController()
    {
        return VerifyFixAsync(
            """
            using Microsoft.AspNetCore.Mvc;

            public class OrdersController : ControllerBase
            {
                public IActionResult {|E128281:List|}() => Ok();
            }
            """,
            """
            using Microsoft.AspNetCore.Authorization;
            using Microsoft.AspNetCore.Mvc;

            [Authorize]
            public class OrdersController : ControllerBase
            {
                public IActionResult List() => Ok();
            }
            """,
            1);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AddsAllowAnonymousToTheAction()
    {
        return VerifyFixAsync(
            """
            using Microsoft.AspNetCore.Mvc;

            public class HealthController : ControllerBase
            {
                public IActionResult {|E128281:Ping|}() => Ok();
            }
            """,
            """
            using Microsoft.AspNetCore.Authorization;
            using Microsoft.AspNetCore.Mvc;

            public class HealthController : ControllerBase
            {
                [AllowAnonymous]
                public IActionResult Ping() => Ok();
            }
            """,
            2);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AddsRequireAuthorizationToTheEndpoint()
    {
        return VerifyFixAsync(
            """
            using Microsoft.AspNetCore.Builder;

            public static class Endpoints
            {
                public static void Configure(WebApplication app)
                {
                    app.{|E128281:MapGet|}("/balance", () => 100);
                }
            }
            """,
            """
            using Microsoft.AspNetCore.Builder;

            public static class Endpoints
            {
                public static void Configure(WebApplication app)
                {
                    app.MapGet("/balance", () => 100).RequireAuthorization();
                }
            }
            """,
            0);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AddsAllowAnonymousToTheEndpoint()
    {
        return VerifyFixAsync(
            """
            using Microsoft.AspNetCore.Builder;

            public static class Endpoints
            {
                public static void Configure(WebApplication app)
                {
                    app.{|E128281:MapGet|}("/health", () => "ok");
                }
            }
            """,
            """
            using Microsoft.AspNetCore.Builder;

            public static class Endpoints
            {
                public static void Configure(WebApplication app)
                {
                    app.MapGet("/health", () => "ok").AllowAnonymous();
                }
            }
            """,
            1);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AppendsRequireAuthorizationAtTheEndOfTheChain()
    {
        return VerifyFixAsync(
            """
            using Microsoft.AspNetCore.Builder;

            public static class Endpoints
            {
                public static void Configure(WebApplication app)
                {
                    app.{|E128281:MapPost|}("/transfer", (int amount) => amount).WithName("Transfer");
                }
            }
            """,
            """
            using Microsoft.AspNetCore.Builder;

            public static class Endpoints
            {
                public static void Configure(WebApplication app)
                {
                    app.MapPost("/transfer", (int amount) => amount).WithName("Transfer").RequireAuthorization();
                }
            }
            """,
            0);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FixesTwoActionsInOneDocument()
    {
        return VerifyFixAsync(
            """
            using Microsoft.AspNetCore.Mvc;

            public class OrdersController : ControllerBase
            {
                public IActionResult {|E128281:List|}() => Ok();

                public IActionResult {|E128281:Delete|}() => NoContent();
            }
            """,
            """
            using Microsoft.AspNetCore.Authorization;
            using Microsoft.AspNetCore.Mvc;

            public class OrdersController : ControllerBase
            {
                [Authorize]
                public IActionResult List() => Ok();

                [Authorize]
                public IActionResult Delete() => NoContent();
            }
            """,
            0);
    }
}
