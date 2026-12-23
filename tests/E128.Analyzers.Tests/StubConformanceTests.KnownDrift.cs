using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace E128.Analyzers.Tests;

public sealed partial class StubConformanceTests
{
    private const string ModifierOnly =
        "The stub changes the kind or a modifier to stay short. The rule resolves the type by metadata name.";

    private const string SyntheticHelper =
        "A synthetic helper type that no analyzer resolves by metadata name.";

    private const string SimplifiedSignature =
        "The stub keeps a shorter signature than the real member. Check the rule before a test relies on the parameter types.";

    private const string ClosedGenericOverload =
        "The stub models a generic TensorPrimitives method as a closed float or double overload. The rule accepts both shapes.";

    /// <summary>
    ///     Stub drift that predates this test, with the reason each entry stays. Fix the stub, then
    ///     delete the entry: the test fails on an entry that no longer matches.
    /// </summary>
    private static readonly ImmutableDictionary<string, string> KnownDrift = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Microsoft.EntityFrameworkCore.DbSet<T>: abstract False, real True"] = ModifierOnly,
        ["Microsoft.EntityFrameworkCore.DbSet<T>: member IEnumerator<T> DbSet<T>.GetEnumerator() has no real counterpart"] = SimplifiedSignature,
        ["Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute: sealed True, real False"] = ModifierOnly,
        ["Microsoft.AspNetCore.Authorization.AuthorizationBuilder: sealed True, real False"] = ModifierOnly,
        ["Microsoft.AspNetCore.Authorization.AuthorizationOptions: sealed True, real False"] = ModifierOnly,
        ["Microsoft.AspNetCore.Authorization.AuthorizationPolicy: sealed True, real False"] = ModifierOnly,
        ["Microsoft.AspNetCore.Builder.EndpointConventionBuilderExtensions: no real type"] = SyntheticHelper,
        ["Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions: member IEndpointConventionBuilder EndpointRouteBuilderExtensions.Map(IEndpointRouteBuilder endpoints, string pattern, Delegate handler) has no real counterpart"] = SimplifiedSignature,
        ["Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions: member IEndpointConventionBuilder EndpointRouteBuilderExtensions.MapControllers(IEndpointRouteBuilder endpoints) has no real counterpart"] = SimplifiedSignature,
        ["Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions: member IEndpointConventionBuilder EndpointRouteBuilderExtensions.MapDelete(IEndpointRouteBuilder endpoints, string pattern, Delegate handler) has no real counterpart"] = SimplifiedSignature,
        ["Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions: member IEndpointConventionBuilder EndpointRouteBuilderExtensions.MapGet(IEndpointRouteBuilder endpoints, string pattern, Delegate handler) has no real counterpart"] = SimplifiedSignature,
        ["Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions: member IEndpointConventionBuilder EndpointRouteBuilderExtensions.MapMethods(IEndpointRouteBuilder endpoints, string pattern, IEnumerable<string> methods, Delegate handler) has no real counterpart"] = SimplifiedSignature,
        ["Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions: member IEndpointConventionBuilder EndpointRouteBuilderExtensions.MapPatch(IEndpointRouteBuilder endpoints, string pattern, Delegate handler) has no real counterpart"] = SimplifiedSignature,
        ["Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions: member IEndpointConventionBuilder EndpointRouteBuilderExtensions.MapPost(IEndpointRouteBuilder endpoints, string pattern, Delegate handler) has no real counterpart"] = SimplifiedSignature,
        ["Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions: member IEndpointConventionBuilder EndpointRouteBuilderExtensions.MapPut(IEndpointRouteBuilder endpoints, string pattern, Delegate handler) has no real counterpart"] = SimplifiedSignature,
        ["Microsoft.AspNetCore.Builder.IEndpointRouteBuilder: no real type"] = SyntheticHelper,
        ["Microsoft.AspNetCore.Builder.StaticAssetsEndpointRouteBuilderExtensions: member IEndpointRouteBuilder StaticAssetsEndpointRouteBuilderExtensions.MapStaticAssets(IEndpointRouteBuilder endpoints) has no real counterpart"] = SimplifiedSignature,
        ["Microsoft.AspNetCore.Builder.StaticFileOptions: sealed True, real False"] = ModifierOnly,
        ["Microsoft.AspNetCore.Builder.WebApplication: member WebApplication WebApplication.Create() has no real counterpart"] = SimplifiedSignature,
        ["Microsoft.AspNetCore.Cors.Infrastructure.CorsPolicyBuilder: sealed True, real False"] = ModifierOnly,
        ["Microsoft.AspNetCore.Http.HttpContext: abstract False, real True"] = ModifierOnly,
        ["Microsoft.AspNetCore.Identity.IdentityResult: sealed True, real False"] = ModifierOnly,
        ["Microsoft.AspNetCore.Mvc.ApiControllerAttribute: sealed True, real False"] = ModifierOnly,
        ["Microsoft.AspNetCore.Mvc.Authorization.AuthorizeFilter: sealed True, real False"] = ModifierOnly,
        ["Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute: sealed True, real False"] = ModifierOnly,
        ["Microsoft.AspNetCore.Mvc.Controller: abstract False, real True"] = ModifierOnly,
        ["Microsoft.AspNetCore.Mvc.ControllerBase: abstract False, real True"] = ModifierOnly,
        ["Microsoft.AspNetCore.Mvc.ControllerBase: member IActionResult ControllerBase.NoContent() has no real counterpart"] = SimplifiedSignature,
        ["Microsoft.AspNetCore.Mvc.ControllerBase: member IActionResult ControllerBase.Ok() has no real counterpart"] = SimplifiedSignature,
        ["Microsoft.AspNetCore.Mvc.ControllerBase: member IActionResult ControllerBase.View() has no real counterpart"] = SimplifiedSignature,
        ["Microsoft.AspNetCore.Mvc.Filters.FilterCollection: member void FilterCollection.Add(object filter) has no real counterpart"] = SimplifiedSignature,
        ["Microsoft.AspNetCore.Mvc.Filters.FilterCollection: sealed True, real False"] = ModifierOnly,
        ["Microsoft.AspNetCore.Mvc.Filters.IAsyncAuthorizationFilter: member Task IAsyncAuthorizationFilter.OnAuthorizationAsync(object context) has no real counterpart"] = SimplifiedSignature,
        ["Microsoft.AspNetCore.Mvc.Filters.IAuthorizationFilter: member void IAuthorizationFilter.OnAuthorization(object context) has no real counterpart"] = SimplifiedSignature,
        ["Microsoft.AspNetCore.Mvc.HttpDeleteAttribute: sealed True, real False"] = ModifierOnly,
        ["Microsoft.AspNetCore.Mvc.HttpGetAttribute: sealed True, real False"] = ModifierOnly,
        ["Microsoft.AspNetCore.Mvc.HttpPatchAttribute: sealed True, real False"] = ModifierOnly,
        ["Microsoft.AspNetCore.Mvc.HttpPostAttribute: sealed True, real False"] = ModifierOnly,
        ["Microsoft.AspNetCore.Mvc.HttpPutAttribute: sealed True, real False"] = ModifierOnly,
        ["Microsoft.AspNetCore.Mvc.IActionResult: kind Class, real Interface"] = ModifierOnly,
        ["Microsoft.AspNetCore.Mvc.IgnoreAntiforgeryTokenAttribute: sealed True, real False"] = ModifierOnly,
        ["Microsoft.AspNetCore.Mvc.MvcOptions: sealed True, real False"] = ModifierOnly,
        ["Microsoft.AspNetCore.Mvc.ValidateAntiForgeryTokenAttribute: sealed True, real False"] = ModifierOnly,
        ["Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions: member int EntityFrameworkQueryableExtensions.SaveChanges<T>(IEnumerable<T> source) has no real counterpart"] = SimplifiedSignature,
        ["Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions: member Task<List<T>> EntityFrameworkQueryableExtensions.ToListAsync<T>(IQueryable<T> source) has no real counterpart"] = SimplifiedSignature,
        ["Microsoft.Extensions.DependencyInjection.ServiceCollectionExtensions: no real type"] = SyntheticHelper,
        ["Microsoft.Extensions.Hosting.HostEnvironmentExtensions: no real type"] = SyntheticHelper,
        ["Microsoft.IdentityModel.Tokens.SecurityKey: abstract False, real True"] = ModifierOnly,
        ["Microsoft.IdentityModel.Tokens.SecurityToken: abstract False, real True"] = ModifierOnly,
        ["Microsoft.IdentityModel.Tokens.SymmetricSecurityKey: sealed True, real False"] = ModifierOnly,
        ["System.IdentityModel.Tokens.Jwt.JwtSecurityToken: member JwtSecurityToken.JwtSecurityToken(byte[] raw) has no real counterpart"] = SimplifiedSignature,
        ["System.Numerics.Tensors.TensorPrimitives: member double TensorPrimitives.Average(ReadOnlySpan<double> values) has no real counterpart"] = ClosedGenericOverload,
        ["System.Numerics.Tensors.TensorPrimitives: member double TensorPrimitives.Max(ReadOnlySpan<double> values) has no real counterpart"] = ClosedGenericOverload,
        ["System.Numerics.Tensors.TensorPrimitives: member double TensorPrimitives.Min(ReadOnlySpan<double> values) has no real counterpart"] = ClosedGenericOverload,
        ["System.Numerics.Tensors.TensorPrimitives: member double TensorPrimitives.Sum(ReadOnlySpan<double> values) has no real counterpart"] = ClosedGenericOverload,
        ["System.Numerics.Tensors.TensorPrimitives: member float TensorPrimitives.Average(ReadOnlySpan<float> values) has no real counterpart"] = ClosedGenericOverload,
        ["System.Numerics.Tensors.TensorPrimitives: member void TensorPrimitives.Add(ReadOnlySpan<double> x, ReadOnlySpan<double> y, Span<double> destination) has no real counterpart"] = ClosedGenericOverload,
        ["System.Numerics.Tensors.TensorPrimitives: member void TensorPrimitives.Asin(ReadOnlySpan<double> x, Span<double> destination) has no real counterpart"] = ClosedGenericOverload,
        ["System.Numerics.Tensors.TensorPrimitives: member void TensorPrimitives.Asin(ReadOnlySpan<float> x, Span<float> destination) has no real counterpart"] = ClosedGenericOverload,
        ["System.Numerics.Tensors.TensorPrimitives: member void TensorPrimitives.Clamp(ReadOnlySpan<double> x, double min, double max, Span<double> destination) has no real counterpart"] = ClosedGenericOverload,
        ["System.Numerics.Tensors.TensorPrimitives: member void TensorPrimitives.Clamp(ReadOnlySpan<float> x, float min, float max, Span<float> destination) has no real counterpart"] = ClosedGenericOverload,
        ["System.Numerics.Tensors.TensorPrimitives: member void TensorPrimitives.ConvertTruncating(ReadOnlySpan<float> x, Span<int> destination) has no real counterpart"] = ClosedGenericOverload,
        ["System.Numerics.Tensors.TensorPrimitives: member void TensorPrimitives.Decrement(ReadOnlySpan<double> x, Span<double> destination) has no real counterpart"] = ClosedGenericOverload,
        ["System.Numerics.Tensors.TensorPrimitives: member void TensorPrimitives.Decrement(ReadOnlySpan<float> x, Span<float> destination) has no real counterpart"] = ClosedGenericOverload,
        ["System.Numerics.Tensors.TensorPrimitives: member void TensorPrimitives.Divide(ReadOnlySpan<double> x, ReadOnlySpan<double> y, Span<double> destination) has no real counterpart"] = ClosedGenericOverload,
        ["System.Numerics.Tensors.TensorPrimitives: member void TensorPrimitives.Increment(ReadOnlySpan<double> x, Span<double> destination) has no real counterpart"] = ClosedGenericOverload,
        ["System.Numerics.Tensors.TensorPrimitives: member void TensorPrimitives.Increment(ReadOnlySpan<float> x, Span<float> destination) has no real counterpart"] = ClosedGenericOverload,
        ["System.Numerics.Tensors.TensorPrimitives: member void TensorPrimitives.IsNaN(ReadOnlySpan<double> x, Span<bool> destination) has no real counterpart"] = ClosedGenericOverload,
        ["System.Numerics.Tensors.TensorPrimitives: member void TensorPrimitives.IsNaN(ReadOnlySpan<float> x, Span<bool> destination) has no real counterpart"] = ClosedGenericOverload,
        ["System.Numerics.Tensors.TensorPrimitives: member void TensorPrimitives.IsPow2(ReadOnlySpan<int> x, Span<bool> destination) has no real counterpart"] = ClosedGenericOverload,
        ["System.Numerics.Tensors.TensorPrimitives: member void TensorPrimitives.LeadingZeroCount(ReadOnlySpan<uint> x, Span<uint> destination) has no real counterpart"] = ClosedGenericOverload,
        ["System.Numerics.Tensors.TensorPrimitives: member void TensorPrimitives.Multiply(ReadOnlySpan<double> x, ReadOnlySpan<double> y, Span<double> destination) has no real counterpart"] = ClosedGenericOverload,
        ["System.Numerics.Tensors.TensorPrimitives: member void TensorPrimitives.Remainder(ReadOnlySpan<double> x, ReadOnlySpan<double> y, Span<double> destination) has no real counterpart"] = ClosedGenericOverload,
        ["System.Numerics.Tensors.TensorPrimitives: member void TensorPrimitives.Remainder(ReadOnlySpan<float> x, ReadOnlySpan<float> y, Span<float> destination) has no real counterpart"] = ClosedGenericOverload,
        ["System.Numerics.Tensors.TensorPrimitives: member void TensorPrimitives.Round(ReadOnlySpan<double> x, int digits, MidpointRounding mode, Span<double> destination) has no real counterpart"] = ClosedGenericOverload,
        ["System.Numerics.Tensors.TensorPrimitives: member void TensorPrimitives.Round(ReadOnlySpan<double> x, Span<double> destination) has no real counterpart"] = ClosedGenericOverload,
        ["System.Numerics.Tensors.TensorPrimitives: member void TensorPrimitives.Round(ReadOnlySpan<float> x, int digits, MidpointRounding mode, Span<float> destination) has no real counterpart"] = ClosedGenericOverload,
        ["System.Numerics.Tensors.TensorPrimitives: member void TensorPrimitives.Round(ReadOnlySpan<float> x, Span<float> destination) has no real counterpart"] = ClosedGenericOverload,
        ["System.Numerics.Tensors.TensorPrimitives: member void TensorPrimitives.Sin(ReadOnlySpan<double> x, Span<double> destination) has no real counterpart"] = ClosedGenericOverload,
        ["System.Numerics.Tensors.TensorPrimitives: member void TensorPrimitives.Sin(ReadOnlySpan<float> x, Span<float> destination) has no real counterpart"] = ClosedGenericOverload,
    }.ToImmutableDictionary(StringComparer.Ordinal);
}
