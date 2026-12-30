using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class GroupAntiforgeryOverrideAnalyzerTests
{
    private static readonly AnalyzerTestOptions Options = new()
    {
        Sources =
        [
            """
            using System;
            using Microsoft.AspNetCore.Routing;

            namespace Microsoft.AspNetCore.Routing
            {
                public interface IEndpointRouteBuilder { }
                public sealed class RouteGroupBuilder : IEndpointRouteBuilder, Builder.IEndpointConventionBuilder { }
            }

            namespace Microsoft.AspNetCore.Builder
            {
                public interface IEndpointConventionBuilder { }
                public sealed class RouteHandlerBuilder : IEndpointConventionBuilder { }

                public static class EndpointRouteBuilderExtensions
                {
                    public static RouteGroupBuilder MapGroup(this IEndpointRouteBuilder endpoints, string prefix) => new();
                    public static RouteHandlerBuilder MapPost(this IEndpointRouteBuilder endpoints, string pattern, Delegate handler) => new();
                }

                public static class RoutingEndpointConventionBuilderExtensions
                {
                    public static TBuilder DisableAntiforgery<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder => builder;
                    public static TBuilder WithMetadata<TBuilder>(this TBuilder builder, params object[] items) where TBuilder : IEndpointConventionBuilder => builder;
                }
            }

            namespace Microsoft.AspNetCore.Antiforgery
            {
                [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
                public sealed class RequireAntiforgeryTokenAttribute(bool required = true) : Attribute
                {
                    public bool RequiresValidation { get; } = required;
                }
            }
            """,
        ],
    };

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_HandlerOptInsOnTheSameGroupBeforeItsOptOut()
    {
        return VerifyAsync("""
                           var group = routes.MapGroup("/sample");
                           {|E128482:group.MapPost("/lambda", [RequireAntiforgeryToken] () => 1)|};
                           {|E128482:EndpointRouteBuilderExtensions.MapPost(handler: Handle, endpoints: group, pattern: "/method")|};
                           group.DisableAntiforgery();
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_RequiredMetadataWithAnOptOutInTheGroupInitializer()
    {
        return VerifyAsync("""
                           var group = routes.MapGroup("/sample").DisableAntiforgery();
                           {|E128482:group.MapPost("/metadata", () => 1)|}.WithMetadata(new RequireAntiforgeryTokenAttribute(true));
                           {|E128482:group.MapPost("/default", () => 1)|}.WithMetadata(new RequireAntiforgeryTokenAttribute());
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WithoutBothExplicitSettingsOnTheSameGroup()
    {
        return VerifyAsync("""
                           var disabled = routes.MapGroup("/disabled");
                           disabled.DisableAntiforgery();
                           disabled.MapPost("/plain", () => 1);
                           disabled.MapPost("/false-handler", [RequireAntiforgeryToken(false)] () => 1);
                           disabled.MapPost("/false-metadata", () => 1).WithMetadata(new RequireAntiforgeryTokenAttribute(false));
                           disabled.MapPost("/unknown-metadata", () => 1).WithMetadata(new RequireAntiforgeryTokenAttribute(flag));
                           var other = routes.MapGroup("/other");
                           other.MapPost("/required", Handle);
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForAnUnrelatedMethodOrLookalikeAttribute()
    {
        return VerifyAsync("""
                           var first = routes.MapGroup("/first");
                           Other.DisableAntiforgery(first);
                           first.MapPost("/required", Handle);
                           var second = routes.MapGroup("/second").DisableAntiforgery();
                           Other.MapPost(second, "/required", Handle);
                           var third = routes.MapGroup("/third").DisableAntiforgery();
                           third.MapPost("/lookalike", [Other.RequireAntiforgeryToken] () => 1);
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForReassignedGroupsAliasedGroupsAndConditionalOptOuts()
    {
        return VerifyAsync("""
                           var reassigned = routes.MapGroup("/first").DisableAntiforgery();
                           reassigned = routes.MapGroup("/second");
                           reassigned.MapPost("/required", Handle);
                           var conditional = routes.MapGroup("/third");
                           if (flag)
                           {
                               conditional.DisableAntiforgery();
                           }

                           conditional.MapPost("/required", Handle);
                           var original = routes.MapGroup("/aliased");
                           var alias = original;
                           alias.DisableAntiforgery();
                           original.MapPost("/required", Handle);
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_OnlyRequiredEndpointAmongUnrelatedMetadata()
    {
        return VerifyAsync("""
                           var labeledGroup = routes.MapGroup("/labeled");
                           labeledGroup.WithMetadata("group label");
                           var group = routes.MapGroup("/sample").DisableAntiforgery();
                           group.MapPost("/labels", () => 1).WithMetadata("first", "second");
                           group.MapPost("/version", () => 1).WithMetadata(new Version("1.0"));
                           object label = "endpoint label";
                           group.MapPost("/local-label", () => 1).WithMetadata(label);
                           {|E128482:group.MapPost("/explicit", Handle)|};
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForUntrackedGroupsAndDelegateValues()
    {
        return VerifyAsync("""
                           RouteGroupBuilder assignedLater;
                           assignedLater = routes.MapGroup("/assigned-later");
                           assignedLater.MapPost("/plain", () => 1);
                           var untracked = new RouteGroupBuilder().DisableAntiforgery();
                           untracked.MapPost("/plain", () => 1);
                           var group = routes.MapGroup("/tracked").DisableAntiforgery();
                           routes.MapPost("/root", () => 1);
                           Func<int> handler = () => 1;
                           group.MapPost("/delegate", handler);
                           """);
    }

    private static Task VerifyAsync(string body)
    {
        return AnalyzerTestRunner.VerifyAsync<GroupAntiforgeryOverrideAnalyzer>(
            $$"""
              using System;
              using Microsoft.AspNetCore.Antiforgery;
              using Microsoft.AspNetCore.Builder;
              using Microsoft.AspNetCore.Routing;

              public static class Sample
              {
                  public static void Configure(IEndpointRouteBuilder routes, bool flag)
                  {
                      {{body}}
                  }

                  [RequireAntiforgeryToken(true)]
                  private static int Handle() => 1;
              }

              public static class Other
              {
                  public static void DisableAntiforgery(RouteGroupBuilder group) { }
                  public static void MapPost(RouteGroupBuilder group, string pattern, Delegate handler) { }
                  public sealed class RequireAntiforgeryTokenAttribute : Attribute { }
              }
              """, options: Options);
    }
}
