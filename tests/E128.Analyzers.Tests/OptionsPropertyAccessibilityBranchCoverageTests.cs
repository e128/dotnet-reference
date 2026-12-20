using System;
using System.Threading.Tasks;
using E128.Analyzers.Design;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class OptionsPropertyAccessibilityBranchCoverageTests
{
    private const string Stubs = """
        using Microsoft.Extensions.DependencyInjection;

        namespace Microsoft.Extensions.Configuration
        {
            public interface IConfiguration
            {
                IConfigurationSection GetSection(string key);
            }
            public interface IConfigurationSection : IConfiguration { }
            public sealed class BinderOptions { public bool BindNonPublicProperties { get; set; } }
        }

        namespace Microsoft.Extensions.Options
        {
            public class OptionsBuilder<T> where T : class { }
        }

        namespace Microsoft.Extensions.DependencyInjection
        {
            public static class OptionsBuilderConfigurationExtensions
            {
                public static Microsoft.Extensions.Options.OptionsBuilder<T> Bind<T>(
                    this Microsoft.Extensions.Options.OptionsBuilder<T> builder,
                    Microsoft.Extensions.Configuration.IConfiguration config,
                    System.Action<Microsoft.Extensions.Configuration.BinderOptions> configureBinder) where T : class
                {
                    return builder;
                }
            }

            public static class OptionsConfigurationServiceCollectionExtensions
            {
                public static void Configure<T>(object services) where T : class { }
            }
        }

        """;

    private const string InstanceBindStubs = """
        namespace Microsoft.Extensions.Options
        {
            public class OptionsBuilder<T> where T : class
            {
                public OptionsBuilder<T> BindConfiguration(string section) => this;
            }
        }

        """;

    private const string ConfigureOnlyStubs = """
        namespace Microsoft.Extensions.DependencyInjection
        {
            public static class OptionsConfigurationServiceCollectionExtensions
            {
                public static void Configure<T>(object services) where T : class { }
            }
        }

        """;

    private const string HiddenOptions = """
        public class MyOptions
        {
            internal string {|E128257:Name|} { get; set; } = string.Empty;
        }
        """;

    private const string MixedMembersOptions = """
        public class MyOptions
        {
            public string Open { get; set; } = string.Empty;
            internal string ReadOnly => string.Empty;
            internal string this[int index] { get => string.Empty; set { } }
            internal string {|E128257:Hidden|} { get; set; } = string.Empty;
        }
        """;

    private const string UnrelatedBindSource = """
        class Other
        {
            public Other Bind(string section) => this;

            public static void Configure<T>(object services) where T : class { }
        }

        class Setup
        {
            void Run(object services)
            {
                new Other().Bind("My");
                Other.Configure<MyOptions>(services);
            }
        }

        """;

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<OptionsPropertyAccessibilityAnalyzer>(code);
    }

    private static string BindWithAction(string argument)
    {
        return $$"""
            class Setup
            {
                void Run(Microsoft.Extensions.Configuration.IConfiguration config, bool enable)
                {
                    System.Action<Microsoft.Extensions.Configuration.BinderOptions> local = _ => { };
                    new Microsoft.Extensions.Options.OptionsBuilder<MyOptions>().Bind(config, {{argument}});
                }

                static void Handler(Microsoft.Extensions.Configuration.BinderOptions options)
                {
                }
            }

            """;
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenBinderActionIsAMethodGroup()
    {
        return VerifyAsync(Stubs + BindWithAction("Handler") + "public class MyOptions { internal string Secret { get; set; } = string.Empty; }");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenBinderActionIsAVariable()
    {
        return VerifyAsync(Stubs + BindWithAction("local") + "public class MyOptions { internal string Secret { get; set; } = string.Empty; }");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenBinderLambdaAssignsNonConstantValue()
    {
        return VerifyAsync(Stubs + BindWithAction("b => b.BindNonPublicProperties = enable") + "public class MyOptions { internal string Secret { get; set; } = string.Empty; }");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenBinderLambdaDisablesNonPublicBinding()
    {
        return VerifyAsync(Stubs + BindWithAction("b => b.BindNonPublicProperties = false") + HiddenOptions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenInstanceBindIsCalledOnBuilder()
    {
        return VerifyAsync(InstanceBindStubs + """
            class Setup
            {
                void Run()
                {
                    new Microsoft.Extensions.Options.OptionsBuilder<MyOptions>().BindConfiguration("My");
                }
            }

            """ + HiddenOptions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenOnlyConfigureExtensionsAreDeclared()
    {
        return VerifyAsync(ConfigureOnlyStubs + """
            class Setup
            {
                void Run(object services)
                {
                    Microsoft.Extensions.DependencyInjection.OptionsConfigurationServiceCollectionExtensions
                        .Configure<MyOptions>(services);
                }
            }

            """ + HiddenOptions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenBindAndConfigureBelongToUnrelatedTypes()
    {
        return VerifyAsync(Stubs + UnrelatedBindSource + "public class MyOptions { internal string Secret { get; set; } = string.Empty; }");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_OnlyHiddenSettablePropertiesAmongOtherMembers()
    {
        return VerifyAsync(InstanceBindStubs + """
            class Setup
            {
                void Run()
                {
                    new Microsoft.Extensions.Options.OptionsBuilder<MyOptions>().BindConfiguration("My");
                }
            }

            """ + MixedMembersOptions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_RejectsNullContext()
    {
        _ = Assert.Throws<ArgumentNullException>(static () => new OptionsPropertyAccessibilityAnalyzer().Initialize(null!));
    }
}
