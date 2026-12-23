using System;
using System.Threading.Tasks;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class MissingEndpointAuthorizationBranchCoverageTests
{
    private static readonly AnalyzerTestOptions Options =
        new() { Sources = [TestStubs.AspNetCoreAuthorization] };

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<MissingEndpointAuthorizationAnalyzer>(code, options: Options);
    }

    private static Task VerifyWithStubsAsync(string stubs, string code)
    {
        return AnalyzerTestRunner.VerifyAsync<MissingEndpointAuthorizationAnalyzer>(
            code,
            options: new AnalyzerTestOptions { Sources = [stubs] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_NullContext_Throws()
    {
        var analyzer = new MissingEndpointAuthorizationAnalyzer();

        _ = Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("services.AddAuthorization(o => o.FallbackPolicy = default);")]
    [InlineData("services.AddAuthorization(o => o.FallbackPolicy = (null));")]
    [InlineData("services.AddAuthorization(o => o.FallbackPolicy = null!);")]
    [InlineData("services.AddAuthorization(o => o.DefaultPolicy = o.DefaultPolicy);")]
    [InlineData("services.AddControllers(o => o.Filters.Add(new object()));")]
    [InlineData("var list = new System.Collections.Generic.List<object>(); list.Add(new AuthorizeFilter());")]
    [InlineData("var holder = new { Items = new System.Collections.Generic.List<object>() }; holder.Items.Add(new AuthorizeFilter());")]
    [InlineData("Func<Action> factory = () => () => { }; factory()();")]
    [InlineData("RequireAuthorization();")]
    [InlineData("app.MapGroup(\"/x\").RequireAuthorization();")]
    public Task Reports_WhenSetupDoesNotProtectControllers(string setup)
    {
        return VerifyAsync($$"""
            using System;
            using Microsoft.AspNetCore.Authorization;
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Mvc;
            using Microsoft.AspNetCore.Mvc.Authorization;
            using Microsoft.Extensions.DependencyInjection;

            public static class Startup
            {
                public static void Configure(IServiceCollection services, WebApplication app)
                {
                    {{setup}}
                }

                private static void RequireAuthorization()
                {
                }
            }

            public class OrdersController : ControllerBase
            {
                public IActionResult {|E128281:List|}() => Ok();
            }
            """);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("services.AddControllers(o => o.Filters.Add(new Microsoft.AspNetCore.Mvc.Authorization.AuthorizeFilter()));")]
    [InlineData("services.AddAuthorization(o => o.FallbackPolicy = o.DefaultPolicy!);")]
    [InlineData("services.AddAuthorizationBuilder().SetFallbackPolicy(new AuthorizationPolicy());")]
    public Task Silent_WhenSetupProtectsControllersThroughAnotherShape(string setup)
    {
        return VerifyAsync($$"""
            using Microsoft.AspNetCore.Authorization;
            using Microsoft.AspNetCore.Mvc;
            using Microsoft.Extensions.DependencyInjection;

            public static class Startup
            {
                public static void Configure(IServiceCollection services)
                {
                    {{setup}}
                }
            }

            public class OrdersController : ControllerBase
            {
                public IActionResult List() => Ok();
            }
            """);
    }

    private const string Controllers_HonorEveryAuthorizationAttributeShapeSource = """
            using System;
            using Microsoft.AspNetCore.Authorization;
            using Microsoft.AspNetCore.Mvc;
            using Microsoft.AspNetCore.Mvc.Filters;

            public sealed class PolicyAttribute : Attribute, IAuthorizeData
            {
                public string Policy { get; set; } = "";
            }

            public sealed class OpenAttribute : Attribute, IAllowAnonymous
            {
            }

            public sealed class SyncGuardAttribute : Attribute, IAuthorizationFilter
            {
                public void OnAuthorization(object context)
                {
                }
            }

            public sealed class RequirePermissionAttribute : Attribute, IFilterMetadata
            {
            }

            public sealed class AccessGuardAttribute : Attribute, IFilterMetadata
            {
            }

            public sealed class AuditAttribute : Attribute, IFilterMetadata
            {
            }

            public sealed class SharedController : ControllerBase
            {
                [Policy]
                public IActionResult A() => Ok();

                [Open]
                public IActionResult B() => Ok();

                [SyncGuard]
                public IActionResult C() => Ok();

                [RequirePermission]
                public IActionResult D() => Ok();

                [AccessGuard]
                public IActionResult E() => Ok();

                [Audit]
                public IActionResult {|E128281:F|}() => Ok();

                public override bool Equals(object obj) => ReferenceEquals(this, obj);

                public override int GetHashCode() => 1;

                public System.Threading.Tasks.ValueTask DisposeAsync() => default;
            }

            public abstract class BaseController : ControllerBase
            {
                public abstract IActionResult Abstract();
            }

            public static class UtilityController
            {
                public static void Run()
                {
                }
            }
            """;

    [Fact]
    [Trait("Category", "CI")]
    public Task Controllers_HonorEveryAuthorizationAttributeShape()
    {
        return VerifyAsync(Controllers_HonorEveryAuthorizationAttributeShapeSource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheNonControllerAndNonActionTypesAreUnavailable()
    {
        return VerifyWithStubsAsync(
            """
            namespace Microsoft.AspNetCore.Mvc
            {
                public class ControllerBase
                {
                }
            }

            namespace Microsoft.AspNetCore.Authorization
            {
                public sealed class AuthorizeAttribute : System.Attribute
                {
                }
            }
            """,
            """
            public class PlainController : Microsoft.AspNetCore.Mvc.ControllerBase
            {
                public void {|E128281:Run|}()
                {
                }

                [Microsoft.AspNetCore.Authorization.Authorize]
                public void Guarded()
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenControllersExistButNoAuthorizationTypesDo()
    {
        return VerifyWithStubsAsync(
            """
            namespace Microsoft.AspNetCore.Mvc
            {
                public class ControllerBase
                {
                }
            }
            """,
            """
            public class PlainController : Microsoft.AspNetCore.Mvc.ControllerBase
            {
                public void Run()
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenNoAspNetCoreSurfaceExists()
    {
        return AnalyzerTestRunner.VerifyAsync<MissingEndpointAuthorizationAnalyzer>("""
            public class OrdersController
            {
                public void List()
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenOnlyTheEndpointSurfaceExists()
    {
        return VerifyWithStubsAsync(
            """
            namespace Microsoft.AspNetCore.Routing
            {
                public interface IEndpointRouteBuilder
                {
                }
            }

            namespace Microsoft.AspNetCore.Builder
            {
                public sealed class WebApplication : Microsoft.AspNetCore.Routing.IEndpointRouteBuilder
                {
                }

                public static class MinimalExtensions
                {
                    public static void MapGet(
                        this Microsoft.AspNetCore.Routing.IEndpointRouteBuilder builder,
                        string pattern,
                        System.Delegate handler)
                    {
                    }
                }
            }
            """,
            """
            using Microsoft.AspNetCore.Builder;

            public static class Endpoints
            {
                public static void Configure(WebApplication app)
                {
                    app.{|E128281:MapGet|}("/x", () => 1);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Endpoints_ReportEveryPublicShape()
    {
        return VerifyAsync("""
            using System;
            using Microsoft.AspNetCore.Authorization;
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Routing;

            public static class Extras
            {
                public static void MapGet(this IEndpointRouteBuilder builder)
                {
                }
            }

            public static class Endpoints
            {
                public static void Configure(WebApplication app, Func<Action> factory)
                {
                    Func<int> handler = () => 1;
                    app.{|E128281:MapGet|}("/local", handler);
                    app.{|E128281:MapGet|}("/method", (Func<string>)Plain);
                    app.{|E128281:MapGet|}("/cast", (Func<int>)(() => 1));
                    app.{|E128281:MapGet|}("/attributed", [Obsolete] () => 1);
                    app.{|E128281:MapGet|}();

                    var grouped = app.MapGroup("/a");
                    var other = app.MapGroup("/b");
                    other.RequireAuthorization();
                    RequireAuthorization();
                    factory()();
                    grouped.{|E128281:MapGet|}("/x", () => 1);
                    ((RouteGroupBuilder)app.MapGroup("/c")).{|E128281:MapGet|}("/x", () => 1);
                    app.MapGroup("/d").MapGroup("/e").{|E128281:MapGet|}("/x", () => 1);

                    RouteGroupBuilder late;
                    late = app.MapGroup("/f");
                    late.{|E128281:MapGet|}("/x", () => 1);

                    foreach (var each in new[] { grouped, other })
                    {
                        each.{|E128281:MapGet|}("/x", () => 1);
                    }
                }

                public static void FromParameter(RouteGroupBuilder routes)
                {
                    routes.{|E128281:MapPost|}("/x", () => 1);
                }

                private static string Plain() => "ok";

                private static void RequireAuthorization()
                {
                }
            }
            """);
    }

    private const string Endpoints_StaySilentForProtectedOrForeignShapesSource = """
            using System;
            using Microsoft.AspNetCore.Authorization;
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Routing;

            public static class Extras
            {
                public static void MapGet(this string value, string pattern, Delegate handler)
                {
                }
            }

            public sealed class Router
            {
                public void MapGet(string pattern, Delegate handler)
                {
                }
            }

            public sealed class OtherRoutes : IEndpointRouteBuilder
            {
            }

            public static class Endpoints
            {
                public static void Configure(WebApplication app, OtherRoutes routes)
                {
                    IEndpointConventionBuilder stored;
                    stored = app.MapGet("/assigned", () => 1);
                    Register(stored);
                    Register(app.MapGet("/argument", () => 1));
                    EndpointRouteBuilderExtensions.MapGet(app, "/static", () => 1);
                    routes.MapGet("/foreign", () => 1);
                    new Router().MapGet("/instance", () => 1);
                    "text".MapGet("/string", () => 1);
                    app.MapGet("/cast", (Func<int>)([Authorize] () => 1));

                    Action later = () =>
                    {
                        var g = app.MapGroup("/q");
                        g.RequireAuthorization();
                        g.MapGet("/x", () => 1);
                    };
                    later();

                    void Local()
                    {
                        var g = app.MapGroup("/r");
                        g.AllowAnonymous();
                        g.MapGet("/x", () => 1);
                    }

                    Local();
                    ((RouteGroupBuilder)app.MapGroup("/s").RequireAuthorization()).MapGet("/x", () => 1);
                }

                public static object Accessor
                {
                    get
                    {
                        var g = WebApplication.Create().MapGroup("/t");
                        g.RequireAuthorization();
                        g.MapGet("/x", () => 1);
                        return g;
                    }
                }

                public static IEndpointConventionBuilder Returned(WebApplication app)
                {
                    return app.MapGet("/ret", () => 1);
                }

                public static IEndpointConventionBuilder Arrow(WebApplication app) => app.MapGet("/arrow", () => 1);

                private static void Register(IEndpointConventionBuilder builder)
                {
                }
            }
            """;

    [Fact]
    [Trait("Category", "CI")]
    public Task Endpoints_StaySilentForProtectedOrForeignShapes()
    {
        return VerifyAsync(Endpoints_StaySilentForProtectedOrForeignShapesSource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheHandlerAttributeCannotBeResolved()
    {
        return AnalyzerTestRunner.VerifyAsync<MissingEndpointAuthorizationAnalyzer>(
            """
            using Microsoft.AspNetCore.Builder;

            public static class Endpoints
            {
                public static void Configure(WebApplication app)
                {
                    app.{|E128281:MapGet|}("/x", [Missing] () => 1);
                }
            }
            """,
            options: new AnalyzerTestOptions
            {
                Sources = [TestStubs.AspNetCoreAuthorization],
                CompilerDiagnostics = CompilerDiagnostics.None
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheActionAttributeCannotBeResolved()
    {
        return AnalyzerTestRunner.VerifyAsync<MissingEndpointAuthorizationAnalyzer>(
            """
            public class OrdersController : Microsoft.AspNetCore.Mvc.ControllerBase
            {
                [Missing]
                public Microsoft.AspNetCore.Mvc.IActionResult {|E128281:List|}() => Ok();
            }
            """,
            options: new AnalyzerTestOptions
            {
                Sources = [TestStubs.AspNetCoreAuthorization],
                CompilerDiagnostics = CompilerDiagnostics.None
            });
    }
}
