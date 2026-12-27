using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class JsonContextHttpOptionsCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<JsonContextHttpOptionsAnalyzer, JsonContextHttpOptionsCodeFixProvider>(
            source,
            fixedCode,
            references: TestReferences.Net100WithAspNetCore,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AddsWebDefaultsAttribute_WhenMissing()
    {
        return VerifyFixAsync(
            """
            #nullable enable
            using System;
            using System.Text.Json;
            using System.Text.Json.Serialization;
            using System.Text.Json.Serialization.Metadata;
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

            static class C
            {
                public static void M(IServiceCollection services)
                {
                    services.ConfigureHttpJsonOptions(static options =>
                        options.SerializerOptions.TypeInfoResolverChain.Insert(0, {|E128431:AppContext.Default|}));
                }
            }
            """,
            """
            #nullable enable
            using System;
            using System.Text.Json;
            using System.Text.Json.Serialization;
            using System.Text.Json.Serialization.Metadata;
            using Microsoft.Extensions.DependencyInjection;

            [JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
            [JsonSerializable(typeof(Payload))]
            partial class AppContext : JsonSerializerContext
            {
                private AppContext() : base(new JsonSerializerOptions()) { }
                public static AppContext Default { get; } = new();
                protected override JsonSerializerOptions? GeneratedSerializerOptions => null;
                public override JsonTypeInfo? GetTypeInfo(Type type) => null;
            }

            sealed record Payload(string Name);

            static class C
            {
                public static void M(IServiceCollection services)
                {
                    services.ConfigureHttpJsonOptions(static options =>
                        options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppContext.Default));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_PrependsWebDefaultsArgument_WhenAttributeHasNamedArgument()
    {
        return VerifyFixAsync(
            """
            #nullable enable
            using System;
            using System.Text.Json;
            using System.Text.Json.Serialization;
            using System.Text.Json.Serialization.Metadata;
            using Microsoft.Extensions.DependencyInjection;

            [JsonSourceGenerationOptions(RespectRequiredConstructorParameters = true)]
            [JsonSerializable(typeof(Payload))]
            partial class AppContext : JsonSerializerContext
            {
                private AppContext() : base(new JsonSerializerOptions()) { }
                public static AppContext Default { get; } = new();
                protected override JsonSerializerOptions? GeneratedSerializerOptions => null;
                public override JsonTypeInfo? GetTypeInfo(Type type) => null;
            }

            sealed record Payload(string Name);

            static class C
            {
                public static void M(IServiceCollection services)
                {
                    services.ConfigureHttpJsonOptions(static options =>
                        options.SerializerOptions.TypeInfoResolverChain.Insert(0, {|E128431:AppContext.Default|}));
                }
            }
            """,
            """
            #nullable enable
            using System;
            using System.Text.Json;
            using System.Text.Json.Serialization;
            using System.Text.Json.Serialization.Metadata;
            using Microsoft.Extensions.DependencyInjection;

            [JsonSourceGenerationOptions(JsonSerializerDefaults.Web, RespectRequiredConstructorParameters = true)]
            [JsonSerializable(typeof(Payload))]
            partial class AppContext : JsonSerializerContext
            {
                private AppContext() : base(new JsonSerializerOptions()) { }
                public static AppContext Default { get; } = new();
                protected override JsonSerializerOptions? GeneratedSerializerOptions => null;
                public override JsonTypeInfo? GetTypeInfo(Type type) => null;
            }

            sealed record Payload(string Name);

            static class C
            {
                public static void M(IServiceCollection services)
                {
                    services.ConfigureHttpJsonOptions(static options =>
                        options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppContext.Default));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AddsWebDefaultsArgument_WhenAttributeHasNoArguments()
    {
        return VerifyFixAsync(
            """
            #nullable enable
            using System;
            using System.Text.Json;
            using System.Text.Json.Serialization;
            using System.Text.Json.Serialization.Metadata;
            using Microsoft.Extensions.DependencyInjection;

            [JsonSourceGenerationOptions]
            [JsonSerializable(typeof(Payload))]
            partial class AppContext : JsonSerializerContext
            {
                private AppContext() : base(new JsonSerializerOptions()) { }
                public static AppContext Default { get; } = new();
                protected override JsonSerializerOptions? GeneratedSerializerOptions => null;
                public override JsonTypeInfo? GetTypeInfo(Type type) => null;
            }

            sealed record Payload(string Name);

            static class C
            {
                public static void M(IServiceCollection services)
                {
                    services.ConfigureHttpJsonOptions(static options =>
                        options.SerializerOptions.TypeInfoResolverChain.Insert(0, {|E128431:AppContext.Default|}));
                }
            }
            """,
            """
            #nullable enable
            using System;
            using System.Text.Json;
            using System.Text.Json.Serialization;
            using System.Text.Json.Serialization.Metadata;
            using Microsoft.Extensions.DependencyInjection;

            [JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
            [JsonSerializable(typeof(Payload))]
            partial class AppContext : JsonSerializerContext
            {
                private AppContext() : base(new JsonSerializerOptions()) { }
                public static AppContext Default { get; } = new();
                protected override JsonSerializerOptions? GeneratedSerializerOptions => null;
                public override JsonTypeInfo? GetTypeInfo(Type type) => null;
            }

            sealed record Payload(string Name);

            static class C
            {
                public static void M(IServiceCollection services)
                {
                    services.ConfigureHttpJsonOptions(static options =>
                        options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppContext.Default));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_ReplacesGeneralDefaults_WithWebDefaults()
    {
        return VerifyFixAsync(
            """
            #nullable enable
            using System;
            using System.Text.Json;
            using System.Text.Json.Serialization;
            using System.Text.Json.Serialization.Metadata;
            using Microsoft.Extensions.DependencyInjection;

            [JsonSourceGenerationOptions(JsonSerializerDefaults.General)]
            [JsonSerializable(typeof(Payload))]
            partial class AppContext : JsonSerializerContext
            {
                private AppContext() : base(new JsonSerializerOptions()) { }
                public static AppContext Default { get; } = new();
                protected override JsonSerializerOptions? GeneratedSerializerOptions => null;
                public override JsonTypeInfo? GetTypeInfo(Type type) => null;
            }

            sealed record Payload(string Name);

            static class C
            {
                public static void M(IServiceCollection services)
                {
                    services.ConfigureHttpJsonOptions(static options =>
                        options.SerializerOptions.TypeInfoResolverChain.Insert(0, {|E128431:AppContext.Default|}));
                }
            }
            """,
            """
            #nullable enable
            using System;
            using System.Text.Json;
            using System.Text.Json.Serialization;
            using System.Text.Json.Serialization.Metadata;
            using Microsoft.Extensions.DependencyInjection;

            [JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
            [JsonSerializable(typeof(Payload))]
            partial class AppContext : JsonSerializerContext
            {
                private AppContext() : base(new JsonSerializerOptions()) { }
                public static AppContext Default { get; } = new();
                protected override JsonSerializerOptions? GeneratedSerializerOptions => null;
                public override JsonTypeInfo? GetTypeInfo(Type type) => null;
            }

            sealed record Payload(string Name);

            static class C
            {
                public static void M(IServiceCollection services)
                {
                    services.ConfigureHttpJsonOptions(static options =>
                        options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppContext.Default));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_EditsContextInAnotherDocument()
    {
        return CodeFixTestRunner.RunAsync<JsonContextHttpOptionsAnalyzer, JsonContextHttpOptionsCodeFixProvider>(
            OtherDocumentRegistration,
            OtherDocumentRegistration.Replace(
                "{|E128431:AppContext.Default|}",
                "AppContext.Default",
                System.StringComparison.Ordinal),
            references: TestReferences.Net100WithAspNetCore,
            options: new CodeFixTestOptions
            {
                CompilerDiagnostics = CompilerDiagnostics.Warnings,
                Documents = [("AppContext.cs", OtherDocumentContext, OtherDocumentFixedContext)]
            });
    }

    private const string OtherDocumentRegistration = """
        #nullable enable
        using Microsoft.Extensions.DependencyInjection;

        static class C
        {
            public static void M(IServiceCollection services)
            {
                services.ConfigureHttpJsonOptions(static options =>
                    options.SerializerOptions.TypeInfoResolverChain.Insert(0, {|E128431:AppContext.Default|}));
            }
        }
        """;

    private const string OtherDocumentContext = """
        #nullable enable
        using System;
        using System.Text.Json;
        using System.Text.Json.Serialization;
        using System.Text.Json.Serialization.Metadata;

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

    private const string OtherDocumentFixedContext = """
        #nullable enable
        using System;
        using System.Text.Json;
        using System.Text.Json.Serialization;
        using System.Text.Json.Serialization.Metadata;

        [JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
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
    public Task NoFix_WhenRespectNullableAnnotationsStillMismatches()
    {
        return CodeFixTestRunner.NoFixAsync<JsonContextHttpOptionsAnalyzer, JsonContextHttpOptionsCodeFixProvider>(
            """
            #nullable enable
            using System;
            using System.Text.Json;
            using System.Text.Json.Serialization;
            using System.Text.Json.Serialization.Metadata;
            using Microsoft.Extensions.DependencyInjection;

            [JsonSourceGenerationOptions(JsonSerializerDefaults.Web, RespectNullableAnnotations = true)]
            [JsonSerializable(typeof(Payload))]
            partial class AppContext : JsonSerializerContext
            {
                private AppContext() : base(new JsonSerializerOptions()) { }
                public static AppContext Default { get; } = new();
                protected override JsonSerializerOptions? GeneratedSerializerOptions => null;
                public override JsonTypeInfo? GetTypeInfo(Type type) => null;
            }

            sealed record Payload(string Name);

            static class C
            {
                public static void M(IServiceCollection services)
                {
                    services.ConfigureHttpJsonOptions(static options =>
                        options.SerializerOptions.TypeInfoResolverChain.Insert(0, {|E128431:AppContext.Default|}));
                }
            }
            """,
            references: TestReferences.Net100WithAspNetCore);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenExplicitNamingPolicyOverridesWebDefaults()
    {
        return CodeFixTestRunner.NoFixAsync<JsonContextHttpOptionsAnalyzer, JsonContextHttpOptionsCodeFixProvider>(
            """
            #nullable enable
            using System;
            using System.Text.Json;
            using System.Text.Json.Serialization;
            using System.Text.Json.Serialization.Metadata;
            using Microsoft.Extensions.DependencyInjection;

            [JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
            [JsonSerializable(typeof(Payload))]
            partial class AppContext : JsonSerializerContext
            {
                private AppContext() : base(new JsonSerializerOptions()) { }
                public static AppContext Default { get; } = new();
                protected override JsonSerializerOptions? GeneratedSerializerOptions => null;
                public override JsonTypeInfo? GetTypeInfo(Type type) => null;
            }

            sealed record Payload(string Name);

            static class C
            {
                public static void M(IServiceCollection services)
                {
                    services.ConfigureHttpJsonOptions(static options =>
                        options.SerializerOptions.TypeInfoResolverChain.Insert(0, {|E128431:AppContext.Default|}));
                }
            }
            """,
            references: TestReferences.Net100WithAspNetCore);
    }
}
