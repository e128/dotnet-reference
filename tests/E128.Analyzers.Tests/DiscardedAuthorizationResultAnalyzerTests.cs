using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DiscardedAuthorizationResultAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<DiscardedAuthorizationResultAnalyzer>(
            code,
            options: new AnalyzerTestOptions { Sources = [AuthorizationTestRuntime.StubSource] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheResultIsAwaitedAsAStatement()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.AspNetCore.Authorization;

                           class C
                           {
                               async Task M(IAuthorizationService service, object user, object resource)
                               {
                                   await {|E128275:service.AuthorizeAsync(user, resource, "CanDelete")|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheResultIsAssignedToADiscard()
    {
        return VerifyAsync("""
                           using Microsoft.AspNetCore.Authorization;

                           class C
                           {
                               void M(IAuthorizationService service, object user, object resource)
                               {
                                   _ = {|E128275:service.AuthorizeAsync(user, resource, "CanDelete")|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenConfigureAwaitDiscardsTheResult()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.AspNetCore.Authorization;

                           class C
                           {
                               async Task M(IAuthorizationService service, object user, object resource)
                               {
                                   await {|E128275:service.AuthorizeAsync(user, resource, "CanDelete")|}.ConfigureAwait(false);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnAuthorizeAsyncExtensionDiscardsTheResult()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.AspNetCore.Authorization;

                           static class Extensions
                           {
                               public static Task<AuthorizationResult> AuthorizeAsync(
                                   this IAuthorizationService service, object resource, string policyName)
                               {
                                   return Task.FromResult(new AuthorizationResult());
                               }
                           }

                           class C
                           {
                               async Task M(IAuthorizationService service, object resource)
                               {
                                   await {|E128275:service.AuthorizeAsync(resource, "CanDelete")|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheResultIsStoredInAVariable()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.AspNetCore.Authorization;

                           class C
                           {
                               async Task M(IAuthorizationService service, object user, object resource)
                               {
                                   var result = await service.AuthorizeAsync(user, resource, "CanDelete");
                                   if (!result.Succeeded)
                                   {
                                       return;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheVariableIsNamedUnderscore()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.AspNetCore.Authorization;

                           class C
                           {
                               async Task M(IAuthorizationService service, object user, object resource)
                               {
                                   var _ = await service.AuthorizeAsync(user, resource, "CanDelete");
                                   if (!_.Succeeded)
                                   {
                                       return;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheResultIsReturned()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.AspNetCore.Authorization;

                           class C
                           {
                               Task<AuthorizationResult> M(
                                   IAuthorizationService service, object user, object resource)
                               {
                                   return service.AuthorizeAsync(user, resource, "CanDelete");
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenACustomAuthorizeAsyncRuns()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           class Custom
                           {
                               public Task<object> AuthorizeAsync()
                               {
                                   return Task.FromResult<object>(new object());
                               }
                           }

                           class C
                           {
                               async Task M(Custom custom)
                               {
                                   await custom.AuthorizeAsync();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheDiscardedCallIsParenthesizedAndNullSuppressed()
    {
        return VerifyAsync("""
                           #nullable enable
                           using System.Threading.Tasks;
                           using Microsoft.AspNetCore.Authorization;

                           class C
                           {
                               async Task M(IAuthorizationService service, object user, object resource)
                               {
                                   await ({|E128275:service.AuthorizeAsync(user, resource, "CanRead")|}!);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnUnderscoreAssignmentStoresTheResult()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.AspNetCore.Authorization;

                           class FieldStore
                           {
                               private AuthorizationResult _;

                               async Task<bool> M(IAuthorizationService service, object user, object resource)
                               {
                                   _ = await service.AuthorizeAsync(user, resource, "CanRead");
                                   return _.Succeeded;
                               }
                           }

                           class PropertyStore
                           {
                               private AuthorizationResult _ { get; set; }

                               async Task<bool> M(IAuthorizationService service, object user, object resource)
                               {
                                   _ = await service.AuthorizeAsync(user, resource, "CanRead");
                                   return _.Succeeded;
                               }
                           }

                           class ParameterStore
                           {
                               async Task<bool> M(IAuthorizationService service, object user, object resource, AuthorizationResult _)
                               {
                                   _ = await service.AuthorizeAsync(user, resource, "CanRead");
                                   return _.Succeeded;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheResultIsTestedDirectly()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.AspNetCore.Authorization;

                           class C
                           {
                               async Task<bool> M(IAuthorizationService service, object user, object resource)
                               {
                                   return (await service.AuthorizeAsync(user, resource, "CanRead")).Succeeded;
                               }
                           }
                           """);
    }
}
