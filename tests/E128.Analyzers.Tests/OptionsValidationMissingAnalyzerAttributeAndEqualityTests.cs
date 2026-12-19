using System;
using System.Threading.Tasks;
using E128.Analyzers.Design;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class OptionsValidationMissingAnalyzerAttributeAndEqualityTests
{
    private const string Stubs = """
        using System;
        using Microsoft.Extensions.Configuration;
        using Microsoft.Extensions.DependencyInjection;
        using Microsoft.Extensions.Options;

        namespace System.ComponentModel.DataAnnotations
        {
            public abstract class ValidationAttribute : Attribute
            {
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
            public sealed class OptionsBuilder<TOptions>
                where TOptions : class
            {
                public OptionsBuilder<TOptions> Validate(Func<TOptions, bool> validate)
                {
                    return this;
                }
            }

            public interface IValidateOptions<TOptions>
                where TOptions : class
            {
            }
        }

        namespace Microsoft.Extensions.DependencyInjection
        {
            using Microsoft.Extensions.Configuration;
            using Microsoft.Extensions.Options;

            public interface IServiceCollection
            {
            }

            public static class OptionsServiceCollectionExtensions
            {
                public static OptionsBuilder<TOptions> AddOptions<TOptions>(this IServiceCollection services)
                    where TOptions : class
                {
                    return new OptionsBuilder<TOptions>();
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
            }
        }

        """;

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<OptionsValidationMissingAnalyzer>(Stubs + code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_NullContext_Throws()
    {
        var analyzer = new OptionsValidationMissingAnalyzer();

        _ = Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForOptionsTypesWithAndWithoutValidationAttributes()
    {
        return VerifyAsync("""
            public class RequiredLikeAttribute : System.ComponentModel.DataAnnotations.ValidationAttribute
            {
            }

            public sealed class StrictRequiredAttribute : RequiredLikeAttribute
            {
            }

            public sealed class PlainOptions
            {
            }

            [Obsolete]
            public sealed class MarkedOptions
            {
            }

            [StrictRequired]
            public sealed class StrictOptions
            {
            }

            [Obsolete]
            [RequiredLike]
            public sealed class MixedOptions
            {
            }

            class Startup
            {
                void Configure(IServiceCollection services, IConfiguration configuration)
                {
                    {|E128179:services.AddOptions<PlainOptions>()|}.Bind(configuration);
                    {|E128179:services.AddOptions<MarkedOptions>()|}.Bind(configuration);
                    {|E128179:services.AddOptions<StrictOptions>()|}.Bind(configuration);
                    {|E128179:services.Configure<MixedOptions>(configuration)|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForChainsThatNeverNameARegistrationOrUseAUserBind()
    {
        return VerifyAsync("""
            public static class UserBindExtensions
            {
                public static OptionsBuilder<TOptions> Bind<TOptions>(this OptionsBuilder<TOptions> builder, string name)
                    where TOptions : class
                {
                    return builder;
                }
            }

            public sealed class MyOptions
            {
            }

            class Startup
            {
                void Configure(IServiceCollection services, Func<Action> factory)
                {
                    factory()();
                    services.AddOptions<MyOptions>().Bind("section");
                    services.AddOptions<MyOptions>().Validate(static options => options is not null).Bind("section");
                }
            }
            """);
    }
}
