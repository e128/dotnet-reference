namespace E128.Analyzers.Tests;

/// <summary>
///     Stub sources shared by paired analyzer and code fix test files. One copy
///     per stub keeps the fake package shapes in one place.
/// </summary>
internal static class TestStubs
{
    /// <summary>
    ///     Synthetic AngleSharp.Dom shape used by the text guard and its fixer tests.
    /// </summary>
    public const string AngleSharpDom =
        """
        namespace AngleSharp.Dom
        {
            public interface INode { string TextContent { get; } }
            public interface IElement : INode { bool IsVisible { get; } }
        }
        """;

    /// <summary>
    ///     Synthetic System.Numerics.Tensors shape used by the span-sum tests.
    /// </summary>
    public const string TensorPrimitives =
        """
        namespace System.Numerics.Tensors
        {
            public static class TensorPrimitives
            {
                public static float Sum(ReadOnlySpan<float> values)
                {
                    return 0f;
                }

                public static double Sum(ReadOnlySpan<double> values)
                {
                    return 0d;
                }

                public static float Max(ReadOnlySpan<float> values)
                {
                    return 0f;
                }

                public static double Max(ReadOnlySpan<double> values)
                {
                    return 0d;
                }

                public static float Min(ReadOnlySpan<float> values)
                {
                    return 0f;
                }

                public static double Min(ReadOnlySpan<double> values)
                {
                    return 0d;
                }

                public static void Add(
                    ReadOnlySpan<float> x,
                    ReadOnlySpan<float> y,
                    Span<float> destination)
                {
                }

                public static void Add(
                    ReadOnlySpan<double> x,
                    ReadOnlySpan<double> y,
                    Span<double> destination)
                {
                }

                public static void Multiply(
                    ReadOnlySpan<float> x,
                    ReadOnlySpan<float> y,
                    Span<float> destination)
                {
                }

                public static void Multiply(
                    ReadOnlySpan<double> x,
                    ReadOnlySpan<double> y,
                    Span<double> destination)
                {
                }

                public static float Average(ReadOnlySpan<float> values)
                {
                    return 0f;
                }

                public static double Average(ReadOnlySpan<double> values)
                {
                    return 0d;
                }

                public static void Divide(
                    ReadOnlySpan<float> x,
                    ReadOnlySpan<float> y,
                    Span<float> destination)
                {
                }

                public static void Divide(
                    ReadOnlySpan<double> x,
                    ReadOnlySpan<double> y,
                    Span<double> destination)
                {
                }

                public static void Remainder(
                    ReadOnlySpan<float> x,
                    ReadOnlySpan<float> y,
                    Span<float> destination)
                {
                }

                public static void Remainder(
                    ReadOnlySpan<double> x,
                    ReadOnlySpan<double> y,
                    Span<double> destination)
                {
                }

                public static void Increment(
                    ReadOnlySpan<float> x,
                    Span<float> destination)
                {
                }

                public static void Increment(
                    ReadOnlySpan<double> x,
                    Span<double> destination)
                {
                }

                public static void Decrement(
                    ReadOnlySpan<float> x,
                    Span<float> destination)
                {
                }

                public static void Decrement(
                    ReadOnlySpan<double> x,
                    Span<double> destination)
                {
                }

                public static void Clamp(
                    ReadOnlySpan<float> x,
                    float min,
                    float max,
                    Span<float> destination)
                {
                }

                public static void Clamp(
                    ReadOnlySpan<double> x,
                    double min,
                    double max,
                    Span<double> destination)
                {
                }

                public static void IsNaN(
                    ReadOnlySpan<float> x,
                    Span<bool> destination)
                {
                }

                public static void IsNaN(
                    ReadOnlySpan<double> x,
                    Span<bool> destination)
                {
                }

                public static void IsPow2(
                    ReadOnlySpan<int> x,
                    Span<bool> destination)
                {
                }

                public static void LeadingZeroCount(
                    ReadOnlySpan<uint> x,
                    Span<uint> destination)
                {
                }

                public static void ConvertTruncating(
                    ReadOnlySpan<float> x,
                    Span<int> destination)
                {
                }

                public static void Asin(
                    ReadOnlySpan<float> x,
                    Span<float> destination)
                {
                }

                public static void Asin(
                    ReadOnlySpan<double> x,
                    Span<double> destination)
                {
                }

                public static void Sin(
                    ReadOnlySpan<float> x,
                    Span<float> destination)
                {
                }

                public static void Sin(
                    ReadOnlySpan<double> x,
                    Span<double> destination)
                {
                }

                public static void Round(
                    ReadOnlySpan<float> x,
                    Span<float> destination)
                {
                }

                public static void Round(
                    ReadOnlySpan<double> x,
                    Span<double> destination)
                {
                }

                public static void Round(
                    ReadOnlySpan<float> x,
                    int digits,
                    System.MidpointRounding mode,
                    Span<float> destination)
                {
                }

                public static void Round(
                    ReadOnlySpan<double> x,
                    int digits,
                    System.MidpointRounding mode,
                    Span<double> destination)
                {
                }
            }
        }
        """;

    /// <summary>
    ///     Synthetic minimal API surface used by the middleware and static-file tests.
    /// </summary>
    public const string AspNetCoreMinimal =
        """
        namespace Microsoft.AspNetCore.Http
        {
            public class HttpContext
            {
                public string TraceIdentifier { get; set; } = "";
            }

            public delegate System.Threading.Tasks.Task RequestDelegate(HttpContext context);
        }

        namespace Microsoft.AspNetCore.Builder
        {
            public interface IApplicationBuilder
            {
            }

            public interface IEndpointRouteBuilder
            {
            }

            public static class UseExtensions
            {
                public static IApplicationBuilder Use(
                    this IApplicationBuilder app,
                    System.Func<Microsoft.AspNetCore.Http.HttpContext, System.Func<System.Threading.Tasks.Task>, System.Threading.Tasks.Task> middleware)
                {
                    return app;
                }

                public static IApplicationBuilder Use(
                    this IApplicationBuilder app,
                    System.Func<Microsoft.AspNetCore.Http.HttpContext, Microsoft.AspNetCore.Http.RequestDelegate, System.Threading.Tasks.Task> middleware)
                {
                    return app;
                }
            }

            public sealed class StaticFileOptions
            {
            }

            public static class StaticFileExtensions
            {
                public static IApplicationBuilder UseStaticFiles(this IApplicationBuilder app)
                {
                    return app;
                }

                public static IApplicationBuilder UseStaticFiles(this IApplicationBuilder app, StaticFileOptions options)
                {
                    return app;
                }
            }

            public static class StaticAssetsEndpointRouteBuilderExtensions
            {
                public static IEndpointRouteBuilder MapStaticAssets(this IEndpointRouteBuilder endpoints)
                {
                    return endpoints;
                }
            }
        }
        """;

    /// <summary>
    ///     Synthetic ASP.NET Core CORS builder used by the wildcard-with-credentials tests.
    /// </summary>
    public const string AspNetCoreCors =
        """
        namespace Microsoft.AspNetCore.Cors.Infrastructure
        {
            public sealed class CorsPolicyBuilder
            {
                public CorsPolicyBuilder AllowAnyOrigin()
                {
                    return this;
                }

                public CorsPolicyBuilder AllowCredentials()
                {
                    return this;
                }

                public CorsPolicyBuilder AllowAnyHeader()
                {
                    return this;
                }

                public CorsPolicyBuilder SetIsOriginAllowed(System.Func<string, bool> isOriginAllowed)
                {
                    return this;
                }

                public CorsPolicyBuilder WithOrigins(params string[] origins)
                {
                    return this;
                }
            }
        }
        """;

    /// <summary>
    ///     Synthetic ASP.NET Core MVC attributes used by the antiforgery tests.
    /// </summary>
    public const string AspNetCoreMvc =
        """
        namespace Microsoft.AspNetCore.Mvc
        {
            public sealed class HttpGetAttribute : System.Attribute
            {
            }

            public sealed class HttpPostAttribute : System.Attribute
            {
            }

            public sealed class HttpPutAttribute : System.Attribute
            {
            }

            public sealed class HttpPatchAttribute : System.Attribute
            {
            }

            public sealed class HttpDeleteAttribute : System.Attribute
            {
            }

            public sealed class ValidateAntiForgeryTokenAttribute : System.Attribute
            {
            }

            public sealed class AutoValidateAntiforgeryTokenAttribute : System.Attribute
            {
            }

            public sealed class IgnoreAntiforgeryTokenAttribute : System.Attribute
            {
            }

            public sealed class ApiControllerAttribute : System.Attribute
            {
            }
        }
        """;

    /// <summary>
    ///     Synthetic Microsoft.IdentityModel.Tokens surface used by the unvalidated
    ///     JWT identity tests.
    /// </summary>
    public const string UnvalidatedJwtTokenBase =
        """
        namespace Microsoft.IdentityModel.Tokens
        {
            public class SecurityToken { }
            public class TokenValidationParameters { }
            public class TokenValidationResult { public bool IsValid { get; set; } }
        }
        """;

    /// <summary>
    ///     Synthetic System.IdentityModel.Tokens.Jwt surface used by the unvalidated
    ///     JWT identity tests.
    /// </summary>
    public const string UnvalidatedJwtSecurityToken =
        """
        namespace System.IdentityModel.Tokens.Jwt
        {
            public class JwtSecurityToken : Microsoft.IdentityModel.Tokens.SecurityToken
            {
                public JwtSecurityToken() { }
                public JwtSecurityToken(string token) { }
                public JwtSecurityToken(byte[] raw) { }
                public System.Collections.Generic.IEnumerable<System.Security.Claims.Claim> Claims => [];
            }
            public class JwtSecurityTokenHandler
            {
                public virtual JwtSecurityToken ReadJwtToken(string token) => new();
                public virtual Microsoft.IdentityModel.Tokens.SecurityToken ReadToken(string token) => new JwtSecurityToken();
                public virtual System.Security.Claims.ClaimsPrincipal ValidateToken(string token, Microsoft.IdentityModel.Tokens.TokenValidationParameters validationParameters, out Microsoft.IdentityModel.Tokens.SecurityToken validatedToken)
                {
                    validatedToken = new();
                    return new();
                }
                public virtual System.Threading.Tasks.Task<Microsoft.IdentityModel.Tokens.TokenValidationResult> ValidateTokenAsync(string token, Microsoft.IdentityModel.Tokens.TokenValidationParameters validationParameters) => System.Threading.Tasks.Task.FromResult(new Microsoft.IdentityModel.Tokens.TokenValidationResult());
            }
        }
        """;

    /// <summary>
    ///     Synthetic Microsoft.IdentityModel.JsonWebTokens surface used by the
    ///     unvalidated JWT identity tests.
    /// </summary>
    public const string UnvalidatedJsonWebToken =
        """
        namespace Microsoft.IdentityModel.JsonWebTokens
        {
            public class JsonWebToken : Microsoft.IdentityModel.Tokens.SecurityToken
            {
                public System.Collections.Generic.IEnumerable<System.Security.Claims.Claim> Claims => [];
                public System.Security.Claims.Claim GetClaim(string name) => new(name, string.Empty);
                public bool TryGetClaim(string name, out System.Security.Claims.Claim claim)
                {
                    claim = GetClaim(name);
                    return true;
                }
            }
            public class JsonWebTokenHandler
            {
                public virtual JsonWebToken ReadJsonWebToken(string token) => new();
                public virtual Microsoft.IdentityModel.Tokens.TokenValidationResult ValidateToken(string token, Microsoft.IdentityModel.Tokens.TokenValidationParameters validationParameters) => new();
            }
        }
        """;

    /// <summary>
    ///     Synthetic authenticated HttpContext used by the unvalidated JWT identity tests.
    /// </summary>
    public const string UnvalidatedJwtHttpContext =
        """
        namespace Microsoft.AspNetCore.Http
        {
            public abstract class HttpContext
            {
                public abstract System.Security.Claims.ClaimsPrincipal User { get; set; }
            }
        }
        """;

    /// <summary>
    ///     Synthetic authentication ticket used by the unvalidated JWT identity tests.
    /// </summary>
    public const string UnvalidatedJwtAuthenticationTicket =
        """
        namespace Microsoft.AspNetCore.Authentication
        {
            public class AuthenticationTicket
            {
                public AuthenticationTicket(System.Security.Claims.ClaimsPrincipal principal, string authenticationScheme) { }
            }
        }
        """;

    /// <summary>
    ///     The full unvalidated JWT identity stub set in one source file.
    /// </summary>
    public const string UnvalidatedJwtStubs =
        UnvalidatedJwtTokenBase + "\n"
                                + UnvalidatedJwtSecurityToken + "\n"
                                + UnvalidatedJsonWebToken + "\n"
                                + UnvalidatedJwtHttpContext + "\n"
                                + UnvalidatedJwtAuthenticationTicket;

    /// <summary>
    ///     Synthetic EF Core query surface used by the EfQueryInLoop tests. The test
    ///     project carries no EF Core package, so the snippets compile against this
    ///     DbSet shape and the ToListAsync extension.
    /// </summary>
    public const string EfQueryInLoopStub =
        """
        using System;
        using System.Collections;
        using System.Collections.Generic;
        using System.Linq;
        using System.Threading.Tasks;
        using Microsoft.EntityFrameworkCore;

        namespace Microsoft.EntityFrameworkCore
        {
            public abstract class DbSet<T> : IQueryable<T>
            {
                public Type ElementType => typeof(T);
                public System.Linq.Expressions.Expression Expression => throw new NotImplementedException();
                public IQueryProvider Provider => throw new NotImplementedException();
                public IEnumerator<T> GetEnumerator() => throw new NotImplementedException();
                IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
            }

            public static class EntityFrameworkQueryableExtensions
            {
                public static Task<List<T>> ToListAsync<T>(this IQueryable<T> source)
                    => throw new NotImplementedException();
            }
        }
        """;

    /// <summary>
    ///     Synthetic EF Core context surface used by the SaveChangesInLoop tests.
    /// </summary>
    public const string SaveChangesInLoopEfStub =
        """
        namespace Microsoft.EntityFrameworkCore
        {
            public class DbContext
            {
                public virtual int SaveChanges() => 0;

                public virtual System.Threading.Tasks.Task<int> SaveChangesAsync(System.Threading.CancellationToken cancellationToken = default)
                    => System.Threading.Tasks.Task.FromResult(0);
            }

            public class DbSet<T>
            {
            }
        }
        """;

    /// <summary>
    ///     Synthetic EF Core extension surface used by the SaveChangesInLoop tests.
    /// </summary>
    public const string SaveChangesInLoopEfExtensionStub =
        """
        namespace Microsoft.EntityFrameworkCore
        {
            public static class EntityFrameworkQueryableExtensions
            {
                public static int SaveChanges<T>(this System.Collections.Generic.IEnumerable<T> source) => 0;
            }
        }
        """;

    /// <summary>
    ///     Synthetic DbConnection used as the prefix source of the AsyncDbIo tests.
    /// </summary>
    public const string AsyncDbIoFakeConnection =
        """
        using System;
        using System.Data;
        using System.Data.Common;

        sealed class FakeConnection : DbConnection
        {
            public override string ConnectionString { get; set; } = string.Empty;
            public override string Database => string.Empty;
            public override string DataSource => string.Empty;
            public override string ServerVersion => string.Empty;
            public override ConnectionState State => ConnectionState.Closed;
            public override void ChangeDatabase(string databaseName) { }
            public override void Close() { }
            public override void Open() { }
            public void Ping() { }
            protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => throw new NotSupportedException();
            protected override DbCommand CreateDbCommand() => throw new NotSupportedException();
        }
        """;

    /// <summary>
    ///     Synthetic ASP.NET Core MVC, authorization, and endpoint routing surface used by the
    ///     endpoint authorization tests.
    /// </summary>
    public const string AspNetCoreAuthorization =
        """
        namespace Microsoft.AspNetCore.Authorization
        {
            public interface IAuthorizeData { string? Policy { get; set; } }
            public interface IAllowAnonymous { }
            public class AuthorizeAttribute : System.Attribute, IAuthorizeData
            {
                public string? Policy { get; set; }
                public string? Roles { get; set; }
            }
            public sealed class AllowAnonymousAttribute : System.Attribute, IAllowAnonymous { }
            public sealed class AuthorizationPolicy { }
            public sealed class AuthorizationOptions
            {
                public AuthorizationPolicy? FallbackPolicy { get; set; }
                public AuthorizationPolicy DefaultPolicy { get; set; } = new AuthorizationPolicy();
            }
            public sealed class AuthorizationBuilder
            {
                public AuthorizationBuilder SetFallbackPolicy(AuthorizationPolicy? policy) => this;
            }
        }

        namespace Microsoft.AspNetCore.Mvc
        {
            public class IActionResult { }
            public class ControllerBase
            {
                protected IActionResult Ok() => new IActionResult();
                protected IActionResult NoContent() => new IActionResult();
                protected IActionResult View() => new IActionResult();
            }
            public class Controller : ControllerBase { }
            public sealed class ApiControllerAttribute : System.Attribute { }
            public sealed class NonControllerAttribute : System.Attribute { }
            public sealed class NonActionAttribute : System.Attribute { }
            public sealed class HttpGetAttribute : System.Attribute
            {
                public HttpGetAttribute() { }
                public HttpGetAttribute(string template) { }
            }
            public sealed class HttpPostAttribute : System.Attribute
            {
                public HttpPostAttribute() { }
                public HttpPostAttribute(string template) { }
            }
            public sealed class HttpPutAttribute : System.Attribute { }
            public sealed class HttpDeleteAttribute : System.Attribute
            {
                public HttpDeleteAttribute() { }
                public HttpDeleteAttribute(string template) { }
            }
            public sealed class HttpPatchAttribute : System.Attribute { }
            public class TypeFilterAttribute : System.Attribute, Microsoft.AspNetCore.Mvc.Filters.IFilterMetadata
            {
                public TypeFilterAttribute(System.Type type) { }
            }
            public sealed class MvcOptions
            {
                public Microsoft.AspNetCore.Mvc.Filters.FilterCollection Filters { get; } = new Microsoft.AspNetCore.Mvc.Filters.FilterCollection();
            }
        }

        namespace Microsoft.AspNetCore.Mvc.Filters
        {
            public interface IFilterMetadata { }
            public abstract class ActionFilterAttribute : System.Attribute, IFilterMetadata { }
            public interface IAuthorizationFilter : IFilterMetadata { void OnAuthorization(object context); }
            public interface IAsyncAuthorizationFilter : IFilterMetadata
            {
                System.Threading.Tasks.Task OnAuthorizationAsync(object context);
            }
            public sealed class FilterCollection { public void Add(object filter) { } }
        }

        namespace Microsoft.AspNetCore.Mvc.Authorization
        {
            public sealed class AuthorizeFilter { }
        }

        namespace Microsoft.AspNetCore.Routing
        {
            public interface IEndpointRouteBuilder { }
            public sealed class RouteGroupBuilder
                : IEndpointRouteBuilder, Microsoft.AspNetCore.Builder.IEndpointConventionBuilder { }
        }

        namespace Microsoft.AspNetCore.Builder
        {
            public interface IEndpointConventionBuilder { }

            public static class EndpointRouteBuilderExtensions
            {
                public static IEndpointConventionBuilder Map(
                    this Microsoft.AspNetCore.Routing.IEndpointRouteBuilder endpoints,
                    string pattern,
                    System.Delegate handler) => null!;

                public static IEndpointConventionBuilder MapGet(
                    this Microsoft.AspNetCore.Routing.IEndpointRouteBuilder endpoints,
                    string pattern,
                    System.Delegate handler) => null!;

                public static IEndpointConventionBuilder MapPost(
                    this Microsoft.AspNetCore.Routing.IEndpointRouteBuilder endpoints,
                    string pattern,
                    System.Delegate handler) => null!;

                public static IEndpointConventionBuilder MapPut(
                    this Microsoft.AspNetCore.Routing.IEndpointRouteBuilder endpoints,
                    string pattern,
                    System.Delegate handler) => null!;

                public static IEndpointConventionBuilder MapDelete(
                    this Microsoft.AspNetCore.Routing.IEndpointRouteBuilder endpoints,
                    string pattern,
                    System.Delegate handler) => null!;

                public static IEndpointConventionBuilder MapPatch(
                    this Microsoft.AspNetCore.Routing.IEndpointRouteBuilder endpoints,
                    string pattern,
                    System.Delegate handler) => null!;

                public static IEndpointConventionBuilder MapMethods(
                    this Microsoft.AspNetCore.Routing.IEndpointRouteBuilder endpoints,
                    string pattern,
                    System.Collections.Generic.IEnumerable<string> methods,
                    System.Delegate handler) => null!;

                public static Microsoft.AspNetCore.Routing.RouteGroupBuilder MapGroup(
                    this Microsoft.AspNetCore.Routing.IEndpointRouteBuilder endpoints,
                    string prefix) => null!;

                public static IEndpointConventionBuilder MapControllers(
                    this Microsoft.AspNetCore.Routing.IEndpointRouteBuilder endpoints) => null!;
            }

            public static class EndpointConventionBuilderExtensions
            {
                public static TBuilder WithName<TBuilder>(this TBuilder builder, string name)
                    where TBuilder : IEndpointConventionBuilder => builder;

                public static TBuilder WithTags<TBuilder>(this TBuilder builder, params string[] tags)
                    where TBuilder : IEndpointConventionBuilder => builder;

                public static TBuilder RequireAuthorization<TBuilder>(this TBuilder builder, params string[] policies)
                    where TBuilder : IEndpointConventionBuilder => builder;

                public static TBuilder AllowAnonymous<TBuilder>(this TBuilder builder)
                    where TBuilder : IEndpointConventionBuilder => builder;
            }

            public sealed class WebApplication : Microsoft.AspNetCore.Routing.IEndpointRouteBuilder
            {
                public static WebApplication Create() => new WebApplication();
            }
        }

        namespace Microsoft.Extensions.DependencyInjection
        {
            public interface IServiceCollection { }

            public static class ServiceCollectionExtensions
            {
                public static IServiceCollection AddAuthorization(
                    this IServiceCollection services,
                    System.Action<Microsoft.AspNetCore.Authorization.AuthorizationOptions> configure) => services;

                public static Microsoft.AspNetCore.Authorization.AuthorizationBuilder AddAuthorizationBuilder(
                    this IServiceCollection services) => new Microsoft.AspNetCore.Authorization.AuthorizationBuilder();

                public static IServiceCollection AddControllers(
                    this IServiceCollection services,
                    System.Action<Microsoft.AspNetCore.Mvc.MvcOptions>? configure = null) => services;
            }
        }
        """;

    /// <summary>
    ///     Synthetic Microsoft.AspNetCore.Http cookie surface used by the security cookie tests.
    /// </summary>
    public const string CookieBuilderSurface =
        """
        namespace Microsoft.AspNetCore.Http
        {
            public enum CookieSecurePolicy
            {
                SameAsRequest,
                Always,
                None
            }

            public class CookieBuilder
            {
                public string? Name { get; set; }
                public bool HttpOnly { get; set; } = true;
                public CookieSecurePolicy SecurePolicy { get; set; }
            }

            public class CookieOptions
            {
                public bool HttpOnly { get; set; }
                public bool Secure { get; set; }
            }
        }
        """;

    /// <summary>
    ///     Synthetic Microsoft.IdentityModel.Tokens signing surface used by the JWT key tests.
    /// </summary>
    public const string IdentityModelTokensSigning =
        """
        namespace Microsoft.IdentityModel.Tokens
        {
            public class SecurityKey { }

            public sealed class SymmetricSecurityKey : SecurityKey
            {
                public SymmetricSecurityKey(byte[] key) { }
            }
        }
        """;

    /// <summary>
    ///     Synthetic Microsoft.AspNetCore.Identity surface used by the hardcoded password tests.
    /// </summary>
    public const string AspNetCoreIdentity =
        """
        namespace Microsoft.AspNetCore.Identity
        {
            public class IdentityUser { }
            public sealed class IdentityResult { }

            public class UserManager<TUser>
                where TUser : class
            {
                public System.Threading.Tasks.Task<IdentityResult> CreateAsync(TUser user, string password)
                    => System.Threading.Tasks.Task.FromResult(new IdentityResult());

                public System.Threading.Tasks.Task<IdentityResult> AddPasswordAsync(TUser user, string password)
                    => System.Threading.Tasks.Task.FromResult(new IdentityResult());

                public System.Threading.Tasks.Task<IdentityResult> ChangePasswordAsync(
                    TUser user,
                    string currentPassword,
                    string newPassword)
                    => System.Threading.Tasks.Task.FromResult(new IdentityResult());

                public System.Threading.Tasks.Task<IdentityResult> ResetPasswordAsync(
                    TUser user,
                    string token,
                    string newPassword)
                    => System.Threading.Tasks.Task.FromResult(new IdentityResult());
            }
        }
        """;

    /// <summary>
    ///     Synthetic hosting environment surface used by the development guard tests.
    /// </summary>
    public const string DevelopmentEnvironment =
        """
        namespace Microsoft.Extensions.Hosting
        {
            public interface IHostEnvironment { string EnvironmentName { get; } }

            public static class HostEnvironmentExtensions
            {
                public static bool IsDevelopment(this IHostEnvironment environment) => true;
                public static bool IsEnvironment(this IHostEnvironment environment, string name) => true;
            }
        }
        """;

    /// <summary>
    ///     The AsyncDbIo connection stub with the Tasks using, for sources that await.
    /// </summary>
    public const string AsyncDbIoFakeConnectionWithTaskUsing =
        """
        using System;
        using System.Data;
        using System.Data.Common;
        using System.Threading.Tasks;

        sealed class FakeConnection : DbConnection
        {
            public override string ConnectionString { get; set; } = string.Empty;
            public override string Database => string.Empty;
            public override string DataSource => string.Empty;
            public override string ServerVersion => string.Empty;
            public override ConnectionState State => ConnectionState.Closed;
            public override void ChangeDatabase(string databaseName) { }
            public override void Close() { }
            public override void Open() { }
            public void Ping() { }
            protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => throw new NotSupportedException();
            protected override DbCommand CreateDbCommand() => throw new NotSupportedException();
        }
        """;
}
