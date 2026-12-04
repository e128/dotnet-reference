using System.Threading.Tasks;
using E128.Analyzers.Design;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class OptionsValidationCodeFixTests
{
    /// <summary>
    ///     The options packages are not part of the reference set, so the snippet declares the
    ///     public surface the rule and the fixer match. ValidateOnStart keeps the framework
    ///     placement in the Microsoft.Extensions.Options extension class.
    /// </summary>
    private const string CoreStubs = """
                                     using System;
                                     using System.ComponentModel.DataAnnotations;
                                     using Microsoft.Extensions.Configuration;
                                     using Microsoft.Extensions.DependencyInjection;
                                     using Microsoft.Extensions.Options;

                                     namespace System.ComponentModel.DataAnnotations
                                     {
                                         public abstract class ValidationAttribute : Attribute
                                         {
                                         }

                                         public sealed class RangeAttribute : ValidationAttribute
                                         {
                                             public RangeAttribute(int minimum, int maximum)
                                             {
                                             }
                                         }
                                     }

                                     namespace Microsoft.Extensions.Configuration
                                     {
                                         public interface IConfiguration
                                         {
                                         }
                                     }

                                     namespace Microsoft.Extensions.Options
                                     {
                                         using System;

                                         public sealed class OptionsBuilder<TOptions>
                                             where TOptions : class
                                         {
                                             public OptionsBuilder<TOptions> Validate(Func<TOptions, bool> validate)
                                             {
                                                 return this;
                                             }
                                         }

                                         public sealed class BinderOptions
                                         {
                                         }

                                         public interface IValidateOptions<TOptions>
                                             where TOptions : class
                                         {
                                             ValidateOptionsResult Validate(string name, TOptions options);
                                         }

                                         public sealed class ValidateOptionsResult
                                         {
                                             public static ValidateOptionsResult Success { get; } = new ValidateOptionsResult();
                                         }

                                         public static class OptionsBuilderExtensions
                                         {
                                             public static OptionsBuilder<TOptions> ValidateOnStart<TOptions>(this OptionsBuilder<TOptions> builder)
                                                 where TOptions : class
                                             {
                                                 return builder;
                                             }
                                         }
                                     }

                                     namespace Microsoft.Extensions.DependencyInjection
                                     {
                                         using System;
                                         using Microsoft.Extensions.Configuration;
                                         using Microsoft.Extensions.Options;

                                         public interface IServiceCollection
                                         {
                                         }

                                         public static class ServiceCollectionServiceExtensions
                                         {
                                             public static IServiceCollection AddSingleton<TService, TImplementation>(this IServiceCollection services)
                                                 where TService : class
                                                 where TImplementation : class, TService
                                             {
                                                 return services;
                                             }
                                         }

                                         public static class OptionsServiceCollectionExtensions
                                         {
                                             public static OptionsBuilder<TOptions> AddOptions<TOptions>(this IServiceCollection services)
                                                 where TOptions : class
                                             {
                                                 return new OptionsBuilder<TOptions>();
                                             }

                                             public static IServiceCollection Configure<TOptions>(this IServiceCollection services, Action<TOptions> configureOptions)
                                                 where TOptions : class
                                             {
                                                 return services;
                                             }

                                             public static IServiceCollection PostConfigure<TOptions>(this IServiceCollection services, Action<TOptions> configureOptions)
                                                 where TOptions : class
                                             {
                                                 return services;
                                             }
                                         }

                                         public static class OptionsConfigurationServiceCollectionExtensions
                                         {
                                             public static IServiceCollection Configure<TOptions>(this IServiceCollection services, IConfiguration configuration)
                                                 where TOptions : class
                                             {
                                                 return services;
                                             }
                                         }

                                         public static class OptionsBuilderConfigurationExtensions
                                         {
                                             public static OptionsBuilder<TOptions> Bind<TOptions>(this OptionsBuilder<TOptions> builder, IConfiguration configuration)
                                                 where TOptions : class
                                             {
                                                 return builder;
                                             }

                                             public static OptionsBuilder<TOptions> BindConfiguration<TOptions>(this OptionsBuilder<TOptions> builder, string sectionName)
                                                 where TOptions : class
                                             {
                                                 return builder;
                                             }
                                         }

                                         public static class OptionsBuilderExtensions
                                         {
                                             public static OptionsBuilder<TOptions> ValidateEagerly<TOptions>(this OptionsBuilder<TOptions> builder)
                                                 where TOptions : class
                                             {
                                                 return builder;
                                             }

                                             public static OptionsBuilder<TOptions> ValidateAllProperties<TOptions>(this OptionsBuilder<TOptions> builder)
                                                 where TOptions : class
                                             {
                                                 return builder;
                                             }
                                         }
                                     }
                                     """;

    private const string DataAnnotationsExtensionsStub = """
                                                         namespace Microsoft.Extensions.DependencyInjection
                                                         {
                                                             using Microsoft.Extensions.Options;

                                                             public static class OptionsBuilderDataAnnotationsExtensions
                                                             {
                                                                 public static OptionsBuilder<TOptions> ValidateDataAnnotations<TOptions>(this OptionsBuilder<TOptions> builder)
                                                                     where TOptions : class
                                                                 {
                                                                     return builder;
                                                                 }
                                                             }
                                                         }
                                                         """;

    private static string WithDataAnnotations(string code)
    {
        return CoreStubs + "\n" + DataAnnotationsExtensionsStub + "\n" + code;
    }

    private static Task VerifyFixAsync(string code, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<OptionsValidationMissingAnalyzer, OptionsValidationCodeFixProvider>(
            WithDataAnnotations(code),
            WithDataAnnotations(fixedCode));
    }

    private static Task VerifyNoFixAsync(string code)
    {
        return CodeFixTestRunner.NoFixAsync<OptionsValidationMissingAnalyzer, OptionsValidationCodeFixProvider>(WithDataAnnotations(code));
    }

    private static Task VerifyNoFixWithoutPackageAsync(string code)
    {
        return CodeFixTestRunner.NoFixAsync<OptionsValidationMissingAnalyzer, OptionsValidationCodeFixProvider>(CoreStubs + "\n" + code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AppendsBothCalls_ToBoundChain()
    {
        return VerifyFixAsync(
            """
            [Range(1, 10)]
            class RetryOptions
            {
                public int Attempts { get; set; }
            }

            class Startup
            {
                void Configure(IServiceCollection services, IConfiguration configuration)
                {
                    {|E128179:services.AddOptions<RetryOptions>()|}.Bind(configuration);
                }
            }
            """,
            """
            [Range(1, 10)]
            class RetryOptions
            {
                public int Attempts { get; set; }
            }

            class Startup
            {
                void Configure(IServiceCollection services, IConfiguration configuration)
                {
                    services.AddOptions<RetryOptions>().Bind(configuration).ValidateDataAnnotations().ValidateOnStart();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AppendsBothCalls_ToWrappedChain()
    {
        return VerifyFixAsync(
            """
            [Range(1, 10)]
            class RetryOptions
            {
                public int Attempts { get; set; }
            }

            class Startup
            {
                void Configure(IServiceCollection services)
                {
                    {|E128179:services.AddOptions<RetryOptions>()|}
                        .BindConfiguration("Retry");
                }
            }
            """,
            """
            [Range(1, 10)]
            class RetryOptions
            {
                public int Attempts { get; set; }
            }

            class Startup
            {
                void Configure(IServiceCollection services)
                {
                    services.AddOptions<RetryOptions>()
                        .BindConfiguration("Retry").ValidateDataAnnotations().ValidateOnStart();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AllExtendsBothChains()
    {
        return VerifyFixAsync(
            """
            [Range(1, 10)]
            class RetryOptions
            {
                public int Attempts { get; set; }
            }

            [Range(0, 5)]
            class LogOptions
            {
                public int Level { get; set; }
            }

            class Startup
            {
                void Configure(IServiceCollection services, IConfiguration configuration)
                {
                    {|E128179:services.AddOptions<RetryOptions>()|}.Bind(configuration);
                    {|E128179:services.AddOptions<LogOptions>()|}.Bind(configuration);
                }
            }
            """,
            """
            [Range(1, 10)]
            class RetryOptions
            {
                public int Attempts { get; set; }
            }

            [Range(0, 5)]
            class LogOptions
            {
                public int Level { get; set; }
            }

            class Startup
            {
                void Configure(IServiceCollection services, IConfiguration configuration)
                {
                    services.AddOptions<RetryOptions>().Bind(configuration).ValidateDataAnnotations().ValidateOnStart();
                    services.AddOptions<LogOptions>().Bind(configuration).ValidateDataAnnotations().ValidateOnStart();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheOptionsTypeHasNoValidationAttributes()
    {
        return VerifyNoFixAsync(
            """
            class PlainOptions
            {
                public int Attempts { get; set; }
            }

            class Startup
            {
                void Configure(IServiceCollection services, IConfiguration configuration)
                {
                    {|E128179:services.AddOptions<PlainOptions>()|}.Bind(configuration);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheDataAnnotationsExtensionIsAbsent()
    {
        return VerifyNoFixWithoutPackageAsync(
            """
            [Range(1, 10)]
            class RetryOptions
            {
                public int Attempts { get; set; }
            }

            class Startup
            {
                void Configure(IServiceCollection services, IConfiguration configuration)
                {
                    {|E128179:services.AddOptions<RetryOptions>()|}.Bind(configuration);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheChainEndsOnTheServiceCollection()
    {
        return VerifyNoFixAsync(
            """
            [Range(1, 10)]
            class RetryOptions
            {
                public int Attempts { get; set; }
            }

            class Startup
            {
                void Configure(IServiceCollection services, IConfiguration configuration)
                {
                    {|E128179:services.Configure<RetryOptions>(configuration)|};
                }
            }
            """);
    }
}
