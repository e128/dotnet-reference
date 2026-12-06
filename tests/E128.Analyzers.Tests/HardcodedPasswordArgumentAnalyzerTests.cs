using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class HardcodedPasswordArgumentAnalyzerTests
{
    private static readonly AnalyzerTestOptions Options =
        new() { Sources = [TestStubs.AspNetCoreIdentity, TestStubs.DevelopmentEnvironment] };

    private const string Usings = """
                                  using System.Net;
                                  using System.Threading.Tasks;
                                  using Microsoft.AspNetCore.Identity;
                                  using Microsoft.Extensions.Hosting;

                                  """;

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<HardcodedPasswordArgumentAnalyzer>(
            Usings + code,
            options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenNetworkCredentialGetsAPasswordLiteral()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M()
                               {
                                   _ = new NetworkCredential("mailer", {|E128285:"FAKE-pass"|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenIdentityMethodsGetPasswordLiterals()
    {
        return VerifyAsync("""
                           class C
                           {
                               async Task M(UserManager<IdentityUser> users, IdentityUser user)
                               {
                                   await users.CreateAsync(user, {|E128285:"FAKE-pass"|});
                                   await users.AddPasswordAsync(user, {|E128285:"FAKE-pass"|});
                                   await users.ChangePasswordAsync(user, {|E128285:"old-pass"|}, {|E128285:"new-pass"|});
                                   await users.ResetPasswordAsync(user, "token", {|E128285:"new-pass"|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThePasswordPassesThroughALocalOrReadonlyField()
    {
        return VerifyAsync("""
                           class C
                           {
                               private static readonly string ReadonlyPassword = "FAKE-pass-readonly";

                               async Task M(UserManager<IdentityUser> users, IdentityUser user)
                               {
                                   var secret = "FAKE-pass-local";
                                   await users.CreateAsync(user, {|E128285:secret|});
                                   await users.AddPasswordAsync(user, {|E128285:ReadonlyPassword|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheValueComesFromConfigurationOrAParameter()
    {
        return VerifyAsync("""
                           class C
                           {
                               async Task M(UserManager<IdentityUser> users, IdentityUser user, string input)
                               {
                                   _ = new NetworkCredential("mailer", input);
                                   _ = new NetworkCredential("mailer", "");
                                   await users.CreateAsync(user, input);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheArgumentIsNamed()
    {
        return VerifyAsync("""
                           class C
                           {
                               async Task M(UserManager<IdentityUser> users, IdentityUser user)
                               {
                                   await users.CreateAsync(user, password: "FAKE-pass");
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForAnUnrelatedMethodWithAStringArgument()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M()
                               {
                                   Open("Server=x;Password=FAKE-pass");
                               }

                               static void Open(string connectionString) { }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_InsideADevelopmentCheck()
    {
        return VerifyAsync("""
                           class C
                           {
                               async Task M(UserManager<IdentityUser> users, IdentityUser user, IHostEnvironment environment)
                               {
                                   if (environment.IsDevelopment())
                                   {
                                       await users.CreateAsync(user, "FAKE-pass");
                                   }

                                   if (environment.IsEnvironment("Development"))
                                   {
                                       await users.AddPasswordAsync(user, "FAKE-pass");
                                   }

                                   var isDevelopment = environment.EnvironmentName == "Development";
                                   if (isDevelopment)
                                   {
                                       await users.ResetPasswordAsync(user, "token", "FAKE-pass");
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForAnUnrelatedManagerWithAPasswordParameter()
    {
        return VerifyAsync("""
                           class UserManager<T>
                           {
                               public void Create(T user, string password) { }
                           }

                           class C
                           {
                               void M(UserManager<object> users)
                               {
                                   users.Create(new object(), "FAKE-pass");
                               }
                           }
                           """);
    }
}
