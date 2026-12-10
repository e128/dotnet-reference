using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class HealthCheckWithoutRegistrationAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheCheckHasNoRegistration()
    {
        return AnalyzerTestRunner.VerifyAsync<HealthCheckWithoutRegistrationAnalyzer>("""
                           namespace Microsoft.Extensions.Diagnostics.HealthChecks
                           {
                               public interface IHealthCheck
                               {
                               }
                           }

                           class {|E128336:DatabaseCheck|} : Microsoft.Extensions.Diagnostics.HealthChecks.IHealthCheck
                           {
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAddCheckNamesTheType()
    {
        return AnalyzerTestRunner.VerifyAsync<HealthCheckWithoutRegistrationAnalyzer>("""
                           namespace Microsoft.Extensions.Diagnostics.HealthChecks
                           {
                               public interface IHealthCheck
                               {
                               }
                           }

                           static class Registration
                           {
                               public static void AddCheck<T>(object builder)
                               {
                               }
                           }

                           class DatabaseCheck : Microsoft.Extensions.Diagnostics.HealthChecks.IHealthCheck
                           {
                           }

                           class Startup
                           {
                               void Configure(object builder)
                               {
                                   Registration.AddCheck<DatabaseCheck>(builder);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCheckInstanceIsRegistered()
    {
        return AnalyzerTestRunner.VerifyAsync<HealthCheckWithoutRegistrationAnalyzer>("""
                           namespace Microsoft.Extensions.Diagnostics.HealthChecks
                           {
                               public interface IHealthCheck
                               {
                               }
                           }

                           static class Registration
                           {
                               public static void AddCheck(object builder, object check)
                               {
                               }
                           }

                           class DatabaseCheck : Microsoft.Extensions.Diagnostics.HealthChecks.IHealthCheck
                           {
                           }

                           class Startup
                           {
                               void Configure(object builder)
                               {
                                   Registration.AddCheck(builder, new DatabaseCheck());
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheTypeIsNotAHealthCheck()
    {
        return AnalyzerTestRunner.VerifyAsync<HealthCheckWithoutRegistrationAnalyzer>("""
                           namespace Microsoft.Extensions.Diagnostics.HealthChecks
                           {
                               public interface IHealthCheck
                               {
                               }
                           }

                           class DatabaseCheck
                           {
                           }
                           """);
    }
}
