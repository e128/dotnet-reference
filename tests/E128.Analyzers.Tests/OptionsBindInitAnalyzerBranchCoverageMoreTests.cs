using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class OptionsBindInitAnalyzerBranchCoverageMoreTests
{
    private const string Stubs = """
                                 namespace Microsoft.Extensions.Configuration
                                 {
                                     public interface IConfiguration
                                     {
                                         IConfigurationSection GetSection(string key);
                                     }

                                     public interface IConfigurationSection : IConfiguration
                                     {
                                     }
                                 }

                                 namespace Microsoft.Extensions.Options
                                 {
                                     public class OptionsBuilder<T> where T : class
                                     {
                                         public OptionsBuilder<T> Bind(Microsoft.Extensions.Configuration.IConfigurationSection section) => this;

                                         public OptionsBuilder<T> ValidateOnStart() => this;
                                     }
                                 }

                                 """;

    private static Task VerifyAsync(string source)
    {
        return AnalyzerTestRunner.VerifyAsync<OptionsBindInitAnalyzer>(Stubs + source);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAConditionalBindIsFollowedByAChainedCall()
    {
        return VerifyAsync("""
                           public class MyOptions
                           {
                               public string Name { get; {|E128033:init|}; }
                           }

                           class Setup
                           {
                               static void Configure(
                                   Microsoft.Extensions.Options.OptionsBuilder<MyOptions> builder,
                                   Microsoft.Extensions.Configuration.IConfiguration config)
                               {
                                   builder?.Bind(config.GetSection("My")).ValidateOnStart();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_OncePerAccessor_WhenTwoBindCallsShareTheType()
    {
        return VerifyAsync("""
                           public class MyOptions
                           {
                               public string Name { get; {|E128033:init|}; }
                           }

                           class Setup
                           {
                               static void Configure(
                                   Microsoft.Extensions.Options.OptionsBuilder<MyOptions> first,
                                   Microsoft.Extensions.Options.OptionsBuilder<MyOptions> second,
                                   Microsoft.Extensions.Configuration.IConfiguration config)
                               {
                                   first.Bind(config.GetSection("One"));
                                   second.Bind(config.GetSection("Two"));
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBoundTypeIsATypeParameter()
    {
        return VerifyAsync("""
                           class Setup
                           {
                               static void Configure<T>(
                                   Microsoft.Extensions.Options.OptionsBuilder<T> builder,
                                   Microsoft.Extensions.Configuration.IConfiguration config)
                                   where T : class
                               {
                                   builder.Bind(config.GetSection("Options"));
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBindReceiverIsDynamic()
    {
        return VerifyAsync("""
                           class Setup
                           {
                               static void Configure(dynamic builder, Microsoft.Extensions.Configuration.IConfiguration config)
                               {
                                   builder.Bind(config.GetSection("Options"));
                               }
                           }
                           """);
    }
}
