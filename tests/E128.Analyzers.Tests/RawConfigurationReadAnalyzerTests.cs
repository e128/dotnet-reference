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

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenARegistrationExtensionReadsItsIConfigurationParameter()
    {
        return AnalyzerTestRunner.VerifyAsync<RawConfigurationReadAnalyzer>("""
                           namespace Microsoft.Extensions.Configuration
                           {
                               public interface IConfiguration
                               {
                                   string? this[string key] { get; }

                                   IConfiguration GetSection(string key);
                               }
                           }

                           interface IServiceCollection
                           {
                           }

                           static class ServiceCollectionExtensions
                           {
                               public static IServiceCollection AddService(
                                   this IServiceCollection services,
                                   Microsoft.Extensions.Configuration.IConfiguration configuration)
                               {
                                   _ = configuration.GetSection("Service");
                                   return services;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenATestMethodBindsAConfigurationSection()
    {
        return AnalyzerTestRunner.VerifyAsync<RawConfigurationReadAnalyzer>("""
                           using System;

                           namespace Microsoft.Extensions.Configuration
                           {
                               public interface IConfiguration
                               {
                                   IConfiguration GetSection(string key);
                               }

                               public interface IConfigurationSectionExtensions
                               {
                               }
                           }

                           static class BindingExtensions
                           {
                               public static void Bind(
                                   this Microsoft.Extensions.Configuration.IConfiguration section,
                                   object options)
                               {
                               }
                           }

                           interface ITestAttribute
                           {
                           }

                           sealed class FactAttribute : Attribute, ITestAttribute
                           {
                           }

                           sealed class TranscriptionOptions
                           {
                               public int Concurrency { get; set; }
                           }

                           sealed class TranscriptionOptionsBindingTests
                           {
                               [Fact]
                               public void Bind()
                               {
                                   Microsoft.Extensions.Configuration.IConfiguration configuration = default!;
                                   var bound = new TranscriptionOptions();
                                   configuration.GetSection("Transcription").Bind(bound);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenALambdaInsideARegistrationExtensionReadsTheConfiguration()
    {
        return AnalyzerTestRunner.VerifyAsync<RawConfigurationReadAnalyzer>("""
                           namespace Microsoft.Extensions.Configuration
                           {
                               public interface IConfiguration
                               {
                                   string? this[string key] { get; }

                                   IConfiguration GetSection(string key);
                               }
                           }

                           interface IServiceCollection
                           {
                           }

                           sealed class WatchOptions
                           {
                           }

                           static class RegistrationExtensions
                           {
                               public static void PostConfigure<T>(
                                   this IServiceCollection services,
                                   System.Action<T> configure)
                                   where T : class
                               {
                               }
                           }

                           static class ServiceCollectionExtensions
                           {
                               public static IServiceCollection AddService(
                                   this IServiceCollection services,
                                   Microsoft.Extensions.Configuration.IConfiguration configuration)
                               {
                                   services.PostConfigure<WatchOptions>(
                                       options => _ = configuration["Service"]);
                                   return services;
                               }
                           }
                           """);
    }
}
