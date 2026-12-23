using System.Threading.Tasks;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class MissingEndpointAuthorizationAnalyzerTests
{
    private static readonly AnalyzerTestOptions Options =
        new() { Sources = [TestStubs.AspNetCoreAuthorization] };

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<MissingEndpointAuthorizationAnalyzer>(code, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForEveryActionOnAnUnprotectedController()
    {
        return VerifyAsync("""
                           using Microsoft.AspNetCore.Mvc;

                           [ApiController]
                           public class OrdersController : ControllerBase
                           {
                               [HttpGet]
                               public IActionResult {|E128281:List|}() => Ok();

                               [HttpDelete("{id}")]
                               public IActionResult {|E128281:Delete|}(int id) => NoContent();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForAPlainClassNamedController()
    {
        return VerifyAsync("""
                           public class ReportsController
                           {
                               public string {|E128281:Export|}() => "csv";
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_OnlyTheActionWithoutAnAttribute()
    {
        return VerifyAsync("""
                           using Microsoft.AspNetCore.Authorization;
                           using Microsoft.AspNetCore.Mvc;

                           public class AccountController : Controller
                           {
                               [Authorize]
                               public IActionResult Profile() => View();

                               public IActionResult {|E128281:Settings|}() => View();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheControllerHasAuthorize()
    {
        return VerifyAsync("""
                           using Microsoft.AspNetCore.Authorization;
                           using Microsoft.AspNetCore.Mvc;

                           [Authorize(Policy = "Admin")]
                           public class AdminController : ControllerBase
                           {
                               public IActionResult Index() => Ok();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheActionAllowsAnonymous()
    {
        return VerifyAsync("""
                           using Microsoft.AspNetCore.Authorization;
                           using Microsoft.AspNetCore.Mvc;

                           public class HealthController : ControllerBase
                           {
                               [AllowAnonymous]
                               public IActionResult Ping() => Ok();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenABaseControllerHasAuthorize()
    {
        return VerifyAsync("""
                           using Microsoft.AspNetCore.Authorization;
                           using Microsoft.AspNetCore.Mvc;

                           [Authorize]
                           public abstract class SecureControllerBase : ControllerBase { }

                           public class InvoicesController : SecureControllerBase
                           {
                               public IActionResult Get() => Ok();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenACustomAttributeDerivesFromAuthorize()
    {
        return VerifyAsync("""
                           using Microsoft.AspNetCore.Authorization;
                           using Microsoft.AspNetCore.Mvc;

                           public sealed class AdminOnlyAttribute : AuthorizeAttribute
                           {
                               public AdminOnlyAttribute() => Roles = "Admin";
                           }

                           [AdminOnly]
                           public class UsersController : ControllerBase
                           {
                               public IActionResult Get() => Ok();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnAuthorizationFilterAttributeIsPresent()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.AspNetCore.Mvc;
                           using Microsoft.AspNetCore.Mvc.Filters;

                           public sealed class AuthorizeAdminAttribute : TypeFilterAttribute
                           {
                               public AuthorizeAdminAttribute() : base(typeof(object)) { }
                           }

                           public sealed class ApiKeyAttribute : System.Attribute, IAsyncAuthorizationFilter
                           {
                               public Task OnAuthorizationAsync(object context) => Task.CompletedTask;
                           }

                           [AuthorizeAdmin]
                           public abstract class BaseAdminController : Controller { }

                           public class ProductsController : BaseAdminController
                           {
                               public IActionResult List() => View();
                           }

                           public class WebhooksController : ControllerBase
                           {
                               [ApiKey]
                               public IActionResult Receive() => Ok();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenOnlyAnUnrelatedFilterIsPresent()
    {
        return VerifyAsync("""
                           using Microsoft.AspNetCore.Mvc;
                           using Microsoft.AspNetCore.Mvc.Filters;

                           public sealed class LogRequestAttribute : ActionFilterAttribute { }

                           [LogRequest]
                           public class OrdersController : ControllerBase
                           {
                               public IActionResult {|E128281:List|}() => Ok();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForMethodsThatAreNotActions()
    {
        return VerifyAsync("""
                           using System;
                           using Microsoft.AspNetCore.Mvc;

                           public class PaymentsController : ControllerBase, IDisposable
                           {
                               [NonAction]
                               public void Helper() { }

                               public static void StaticHelper() { }

                               private void PrivateHelper() { }

                               public override string ToString() => "x";

                               public void Dispose() { }
                           }
                           """);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("services.AddAuthorization(o => o.FallbackPolicy = o.DefaultPolicy);")]
    [InlineData("services.AddAuthorizationBuilder().SetFallbackPolicy(new AuthorizationPolicy());")]
    [InlineData("services.AddControllers(o => o.Filters.Add(new AuthorizeFilter()));")]
    public Task Silent_WhenGlobalProtectionCoversControllers(string setup)
    {
        return VerifyAsync($$"""
                            using Microsoft.AspNetCore.Authorization;
                            using Microsoft.AspNetCore.Mvc;
                            using Microsoft.AspNetCore.Mvc.Authorization;
                            using Microsoft.Extensions.DependencyInjection;

                            public static class Startup
                            {
                                public static void Configure(IServiceCollection services) { {{setup}} }
                            }

                            public class OrdersController : ControllerBase
                            {
                                public IActionResult List() => Ok();
                            }
                            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMapControllersRequiresAuthorization()
    {
        return VerifyAsync("""
                           using Microsoft.AspNetCore.Builder;
                           using Microsoft.AspNetCore.Mvc;

                           public static class Startup
                           {
                               public static void Configure(WebApplication app) => app.MapControllers().RequireAuthorization();
                           }

                           public class OrdersController : ControllerBase
                           {
                               public IActionResult List() => Ok();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheFallbackPolicyIsNull()
    {
        return VerifyAsync("""
                           using Microsoft.AspNetCore.Authorization;
                           using Microsoft.AspNetCore.Mvc;
                           using Microsoft.Extensions.DependencyInjection;

                           public static class Startup
                           {
                               public static void Configure(IServiceCollection services) =>
                                   services.AddAuthorization(o => o.FallbackPolicy = null);
                           }

                           public class OrdersController : ControllerBase
                           {
                               public IActionResult {|E128281:List|}() => Ok();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForClassesThatAreNotControllers()
    {
        return VerifyAsync("""
                           using Microsoft.AspNetCore.Mvc;

                           public class OrderService
                           {
                               public void Save() { }
                           }

                           [NonController]
                           public class LegacyController
                           {
                               public void Run() { }
                           }

                           internal class InternalController : ControllerBase
                           {
                               public IActionResult Get() => Ok();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForEndpointsMappedOnTheApp()
    {
        return VerifyAsync("""
                           using Microsoft.AspNetCore.Builder;

                           public static class Endpoints
                           {
                               public static void Configure(WebApplication app)
                               {
                                   app.{|E128281:MapGet|}("/balance", () => 100);
                                   app.{|E128281:MapPost|}("/transfer", (int amount) => amount).WithName("Transfer");
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheChainRequiresAuthorization()
    {
        return VerifyAsync("""
                           using Microsoft.AspNetCore.Builder;

                           public static class Endpoints
                           {
                               public static void Configure(WebApplication app)
                               {
                                   app.MapGet("/balance", () => 100).RequireAuthorization();
                                   app.MapGet("/admin", () => 1).WithName("Admin").RequireAuthorization("AdminPolicy");
                                   app.MapGet("/health", () => "ok").AllowAnonymous();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheHandlerHasAnAuthorizationAttribute()
    {
        return VerifyAsync("""
                           using System;
                           using Microsoft.AspNetCore.Authorization;
                           using Microsoft.AspNetCore.Builder;

                           public static class Endpoints
                           {
                               public static void Configure(WebApplication app)
                               {
                                   app.MapGet("/balance", [Authorize] () => 100);
                                   app.MapGet("/public", (Func<string>)Public);
                               }

                               [AllowAnonymous]
                               public static string Public() => "ok";
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheGroupRequiresAuthorization()
    {
        return VerifyAsync("""
                           using Microsoft.AspNetCore.Builder;
                           using Microsoft.AspNetCore.Routing;

                           public static class Endpoints
                           {
                               public static void Configure(WebApplication app)
                               {
                                   var api = app.MapGroup("/api").RequireAuthorization();
                                   api.MapGet("/orders", () => 1);

                                   var users = api.MapGroup("/users");
                                   users.MapDelete("/{id}", (int id) => id);

                                   var admin = app.MapGroup("/admin");
                                   admin.RequireAuthorization("Admin");
                                   admin.MapPost("/reset", () => 1);

                                   app.MapGroup("/v2").RequireAuthorization().MapGet("/orders", () => 1);
                                   app.MapGroup("/v3").RequireAuthorization().MapGet("/orders", () => 1);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForEndpointsOnAnUnprotectedGroup()
    {
        return VerifyAsync("""
                           using Microsoft.AspNetCore.Builder;

                           public static class Endpoints
                           {
                               public static void Configure(WebApplication app)
                               {
                                   var api = app.MapGroup("/api").WithTags("Orders");
                                   api.{|E128281:MapGet|}("/orders", () => 1);

                                   app.MapGroup("/v2").{|E128281:MapPut|}("/orders", () => 1);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBuilderComesFromElsewhere()
    {
        return VerifyAsync("""
                           using Microsoft.AspNetCore.Builder;
                           using Microsoft.AspNetCore.Routing;

                           public static class Endpoints
                           {
                               public static void Configure(WebApplication app)
                               {
                                   var endpoint = app.MapGet("/stored", () => 1);
                                   endpoint.RequireAuthorization();
                               }

                               public static void MapOrders(this IEndpointRouteBuilder routes) =>
                                   routes.MapGet("/orders", () => 1);
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAFallbackPolicyCoversMinimalApis()
    {
        return VerifyAsync("""
                           using Microsoft.AspNetCore.Authorization;
                           using Microsoft.AspNetCore.Builder;
                           using Microsoft.Extensions.DependencyInjection;

                           public static class Endpoints
                           {
                               public static void Configure(WebApplication app)
                               {
                                   app.MapGet("/balance", () => 100);
                               }

                               public static void Services(IServiceCollection services) =>
                                   services.AddAuthorization(o => o.FallbackPolicy = o.DefaultPolicy);
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenOnlyMvcIsProtected()
    {
        return VerifyAsync("""
                           using Microsoft.AspNetCore.Builder;

                           public static class Endpoints
                           {
                               public static void Configure(WebApplication app)
                               {
                                   app.MapControllers().RequireAuthorization();
                                   app.{|E128281:MapGet|}("/balance", () => 100);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCompilationIsATestProject()
    {
        return AnalyzerTestRunner.VerifyAsync<MissingEndpointAuthorizationAnalyzer>(
            """
            using Microsoft.AspNetCore.Mvc;

            public class OrdersController : ControllerBase
            {
                [Xunit.Fact]
                public void T() { }

                public IActionResult List() => Ok();
            }
            """,
            options: new AnalyzerTestOptions
            {
                Sources = [TestStubs.AspNetCoreAuthorization],
                AdditionalReferences = [MetadataReference.CreateFromFile(typeof(FactAttribute).Assembly.Location)]
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenARealAuthorizationFilterAttributeIsPresent()
    {
        return AnalyzerTestRunner.VerifyAsync<MissingEndpointAuthorizationAnalyzer>(
            """
            using Microsoft.AspNetCore.Mvc;

            public sealed class RequirePermissionAttribute : TypeFilterAttribute
            {
                public RequirePermissionAttribute() : base(typeof(object)) { }
            }

            [RequirePermission]
            public class OrdersController : ControllerBase
            {
                public IActionResult List() => Ok();
            }
            """,
            options: new AnalyzerTestOptions { References = TestReferences.Net100WithAspNetCore });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenOnlyARealUnrelatedFilterIsPresent()
    {
        return AnalyzerTestRunner.VerifyAsync<MissingEndpointAuthorizationAnalyzer>(
            """
            using Microsoft.AspNetCore.Mvc;
            using Microsoft.AspNetCore.Mvc.Filters;

            public sealed class LogRequestAttribute : ActionFilterAttribute { }

            [LogRequest]
            public class OrdersController : ControllerBase
            {
                public IActionResult {|E128281:List|}() => Ok();
            }
            """,
            options: new AnalyzerTestOptions { References = TestReferences.Net100WithAspNetCore });
    }
}
