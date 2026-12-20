using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class SensitiveDiagnosticsEnabledAnalyzerTests
{
    private const string Stubs = """
        namespace Microsoft.EntityFrameworkCore
        {
            public class DbContextOptionsBuilder
            {
                public DbContextOptionsBuilder EnableSensitiveDataLogging(bool enable = true) => this;
            }
        }

        namespace Microsoft.IdentityModel.Logging
        {
            public static class IdentityModelEventSource
            {
                public static bool ShowPII { get; set; }
                public static bool LogCompleteSecurityArtifact { get; set; }
            }
        }

        class HostEnvironment
        {
            public bool IsDevelopment() => true;
            public bool IsEnvironment(string environment) => environment == "Development";
        }
        """;

    private static Task VerifyAsync(string body)
    {
        return AnalyzerTestRunner.VerifyAsync<SensitiveDiagnosticsEnabledAnalyzer>(
            Stubs
            + "\nclass C\n{\n    void M(Microsoft.EntityFrameworkCore.DbContextOptionsBuilder options, HostEnvironment env)\n    {\n"
            + body
            + "\n    }\n}");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task EnableSensitiveDataLogging_Fires()
    {
        return VerifyAsync("        {|E128348:options.EnableSensitiveDataLogging()|};");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task IdentityModelSwitches_Fire()
    {
        return VerifyAsync("""
                    {|E128348:Microsoft.IdentityModel.Logging.IdentityModelEventSource.ShowPII = true|};
                    {|E128348:Microsoft.IdentityModel.Logging.IdentityModelEventSource.LogCompleteSecurityArtifact = true|};
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task DevelopmentGuard_IsSilent()
    {
        return VerifyAsync("""
                    if (env.IsDevelopment())
                    {
                        options.EnableSensitiveDataLogging();
                        Microsoft.IdentityModel.Logging.IdentityModelEventSource.ShowPII = true;
                    }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task DisabledSwitch_IsSilent()
    {
        return VerifyAsync("        options.EnableSensitiveDataLogging(false);");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheEnvironmentGuardUsesADevelopmentConstant()
    {
        return VerifyAsync("""
                    const string environment = "Development";
                    if (env.IsEnvironment(environment))
                    {
                        options.EnableSensitiveDataLogging(true);
                    }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheEnvironmentGuardDoesNotProveDevelopment()
    {
        return VerifyAsync("""
                    if (env.IsEnvironment("Production"))
                    {
                        {|E128348:options.EnableSensitiveDataLogging(true)|};
                    }

                    var environment = string.Concat("Devel", "opment");
                    if (env.IsEnvironment(environment))
                    {
                        {|E128348:options.EnableSensitiveDataLogging(true)|};
                    }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheSwitchIsInTheGuardElseBranch()
    {
        return VerifyAsync("""
                    if (env.IsDevelopment())
                    {
                        options.EnableSensitiveDataLogging(true);
                    }
                    else
                    {
                        {|E128348:options.EnableSensitiveDataLogging(true)|};
                    }
            """);
    }
}
