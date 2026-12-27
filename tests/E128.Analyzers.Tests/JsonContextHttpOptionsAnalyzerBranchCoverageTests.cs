using System;
using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class JsonContextHttpOptionsAnalyzerBranchCoverageTests
{
    private static readonly AnalyzerTestOptions Options = new() { References = TestReferences.Net100WithAspNetCore };

    private static readonly AnalyzerTestOptions LenientOptions = new()
    {
        References = TestReferences.Net100WithAspNetCore,
        CompilerDiagnostics = CompilerDiagnostics.None
    };

    private const string Prelude = """
        #nullable enable
        using System;
        using System.Text.Json;
        using System.Text.Json.Serialization;
        using System.Text.Json.Serialization.Metadata;
        using Microsoft.AspNetCore.Http.Json;
        using Microsoft.Extensions.DependencyInjection;

        [JsonSerializable(typeof(Payload))]
        partial class AppContext : JsonSerializerContext
        {
            private AppContext() : base(new JsonSerializerOptions()) { }
            public static AppContext Default { get; } = new();
            protected override JsonSerializerOptions? GeneratedSerializerOptions => null;
            public override JsonTypeInfo? GetTypeInfo(Type type) => null;
        }

        sealed record Payload(string Name);

        """;

    [Fact]
    [Trait("Category", "CI")]
    public void Throws_WhenAnalysisContextIsNull()
    {
        _ = Assert.Throws<ArgumentNullException>(static () => new JsonContextHttpOptionsAnalyzer().Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenConfigureCallIsUnresolved()
    {
        return VerifyAsync(
            """
            static class C
            {
                public static void M()
                {
                    ConfigureHttpJsonOptions();
                }
            }
            """,
            LenientOptions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLambdaIsParenthesized()
    {
        return VerifyAsync(
            """
            static class C
            {
                public static void M(IServiceCollection services)
                {
                    services.ConfigureHttpJsonOptions(static (JsonOptions options) =>
                        options.SerializerOptions.TypeInfoResolverChain.Insert(0, {|E128431:AppContext.Default|}));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLambdaAddsResolver()
    {
        return VerifyAsync(
            """
            static class C
            {
                public static void M(IServiceCollection services)
                {
                    services.ConfigureHttpJsonOptions(static options =>
                        options.SerializerOptions.TypeInfoResolverChain.Add({|E128431:AppContext.Default|}));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenSerializerOptionsIsNotFollowedByResolverMember()
    {
        return VerifyAsync(
            """
            static class C
            {
                public static void M(IServiceCollection services)
                {
                    services.ConfigureHttpJsonOptions(static options =>
                        _ = options.SerializerOptions);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTypeInfoResolverIsReadFromAnAssignment()
    {
        return VerifyAsync(
            """
            static class C
            {
                public static void M(IServiceCollection services)
                {
                    services.ConfigureHttpJsonOptions(static options =>
                        _ = options.SerializerOptions.TypeInfoResolver);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTypeInfoResolverChainUsesAnUnsupportedMethod()
    {
        return VerifyAsync(
            """
            static class C
            {
                public static void M(IServiceCollection services)
                {
                    services.ConfigureHttpJsonOptions(static options =>
                        options.SerializerOptions.TypeInfoResolverChain.Clear());
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRegisteredDefaultIsAField()
    {
        return VerifyAsync(
            """
            static class NotAContext
            {
                public static IJsonTypeInfoResolver Default = AppContext.Default;
            }

            static class C
            {
                public static void M(IServiceCollection services)
                {
                    services.ConfigureHttpJsonOptions(static options =>
                        options.SerializerOptions.TypeInfoResolver = NotAContext.Default);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRegisteredDefaultIsAnInstanceProperty()
    {
        return VerifyAsync(
            """
            sealed class Holder
            {
                public static Holder Instance { get; } = new();
                public IJsonTypeInfoResolver Default => AppContext.Default;
            }

            static class C
            {
                public static void M(IServiceCollection services)
                {
                    services.ConfigureHttpJsonOptions(static options =>
                        options.SerializerOptions.TypeInfoResolver = Holder.Instance.Default);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRegisteredDefaultTypeIsNotAContext()
    {
        return VerifyAsync(
            """
            static class Helper
            {
                public static IJsonTypeInfoResolver Default => AppContext.Default;
            }

            static class C
            {
                public static void M(IServiceCollection services)
                {
                    services.ConfigureHttpJsonOptions(static options =>
                        options.SerializerOptions.TypeInfoResolver = Helper.Default);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_Once_WhenContextIsRegisteredTwice()
    {
        return VerifyAsync(
            """
            static class C
            {
                public static void M(IServiceCollection services)
                {
                    services.ConfigureHttpJsonOptions(static options =>
                    {
                        options.SerializerOptions.TypeInfoResolverChain.Insert(0, {|E128431:AppContext.Default|});
                        options.SerializerOptions.TypeInfoResolverChain.Insert(1, AppContext.Default);
                    });
                }
            }
            """);
    }

    private static Task VerifyAsync(string body, AnalyzerTestOptions? options = null)
    {
        return AnalyzerTestRunner.VerifyAsync<JsonContextHttpOptionsAnalyzer>(
            Prelude + body,
            options: options ?? Options);
    }
}
