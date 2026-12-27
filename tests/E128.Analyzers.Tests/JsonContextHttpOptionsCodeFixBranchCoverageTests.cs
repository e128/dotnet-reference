using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class JsonContextHttpOptionsCodeFixBranchCoverageTests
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
    public Task Fix_AddsWebDefaultsArgument_WhenAttributeHasEmptyArgumentList()
    {
        return VerifyFixAsync(
            """
            #nullable enable
            using System;
            using System.Text.Json;
            using System.Text.Json.Serialization;
            using System.Text.Json.Serialization.Metadata;
            using Microsoft.Extensions.DependencyInjection;

            [JsonSourceGenerationOptions()]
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
    public Task Fix_AddsWebDefaultsAttribute_WhenPartialDeclarationHasNoAttributes()
    {
        return VerifyFixAsync(PartialDeclarationSource, PartialDeclarationFixed);
    }

    private const string PartialDeclarationSource = """
        #nullable enable
        using System;
        using System.Text.Json;
        using System.Text.Json.Serialization;
        using System.Text.Json.Serialization.Metadata;
        using Microsoft.Extensions.DependencyInjection;

        partial class AppContext
        {
        }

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
        """;

    private const string PartialDeclarationFixed = """
        #nullable enable
        using System;
        using System.Text.Json;
        using System.Text.Json.Serialization;
        using System.Text.Json.Serialization.Metadata;
        using Microsoft.Extensions.DependencyInjection;

        [JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
        partial class AppContext
        {
        }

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
        """;
}
