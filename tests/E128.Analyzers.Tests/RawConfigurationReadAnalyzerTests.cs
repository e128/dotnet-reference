using System.Threading.Tasks;
using E128.Analyzers.Design;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class RawConfigurationReadAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAServiceReadsAConfigurationKey()
    {
        return AnalyzerTestRunner.VerifyAsync<RawConfigurationReadAnalyzer>("""
                           namespace Microsoft.Extensions.Configuration
                           {
                               public interface IConfiguration
                               {
                                   string? this[string key] { get; }
                               }
                           }

                           class Service
                           {
                               private readonly Microsoft.Extensions.Configuration.IConfiguration _configuration;

                               public Service(Microsoft.Extensions.Configuration.IConfiguration configuration)
                               {
                                   _configuration = configuration;
                               }

                               public string? Read()
                               {
                                   return {|E128338:_configuration["key"]|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenProgramReadsAConfigurationKey()
    {
        return AnalyzerTestRunner.VerifyAsync<RawConfigurationReadAnalyzer>("""
                           namespace Microsoft.Extensions.Configuration
                           {
                               public interface IConfiguration
                               {
                                   string? this[string key] { get; }
                               }
                           }

                           class Program
                           {
                               public static string? Read(Microsoft.Extensions.Configuration.IConfiguration configuration)
                               {
                                   return configuration["key"];
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnOptionsSetupReadsAConfigurationKey()
    {
        return AnalyzerTestRunner.VerifyAsync<RawConfigurationReadAnalyzer>("""
                           namespace Microsoft.Extensions.Configuration
                           {
                               public interface IConfiguration
                               {
                                   string? this[string key] { get; }
                               }
                           }

                           class ServiceOptionsSetup
                           {
                               public static string? Read(Microsoft.Extensions.Configuration.IConfiguration configuration)
                               {
                                   return configuration["key"];
                               }
                           }
                           """);
    }
}
