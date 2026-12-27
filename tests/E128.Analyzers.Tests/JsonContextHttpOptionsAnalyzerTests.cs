using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class JsonContextHttpOptionsAnalyzerTests
{
    private static readonly AnalyzerTestOptions Options = new() { References = TestReferences.Net100WithAspNetCore };

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenContextHasNoOptionsAttribute()
    {
        return AnalyzerTestRunner.VerifyAsync<JsonContextHttpOptionsAnalyzer>("""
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
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAttributeLacksWebDefaults()
    {
        return AnalyzerTestRunner.VerifyAsync<JsonContextHttpOptionsAnalyzer>("""
            #nullable enable
            using System;
            using System.Text.Json;
            using System.Text.Json.Serialization;
            using System.Text.Json.Serialization.Metadata;
            using Microsoft.Extensions.DependencyInjection;

            [JsonSourceGenerationOptions(WriteIndented = true)]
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
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenWebDefaultsStillConflictWithRespectNullableAnnotations()
    {
        return AnalyzerTestRunner.VerifyAsync<JsonContextHttpOptionsAnalyzer>("""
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
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAttributeSetsDefaultIgnoreCondition()
    {
        return AnalyzerTestRunner.VerifyAsync<JsonContextHttpOptionsAnalyzer>("""
            #nullable enable
            using System;
            using System.Text.Json;
            using System.Text.Json.Serialization;
            using System.Text.Json.Serialization.Metadata;
            using Microsoft.Extensions.DependencyInjection;

            [JsonSourceGenerationOptions(DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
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
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAttributeSetsIncludeFields()
    {
        return AnalyzerTestRunner.VerifyAsync<JsonContextHttpOptionsAnalyzer>("""
            #nullable enable
            using System;
            using System.Text.Json;
            using System.Text.Json.Serialization;
            using System.Text.Json.Serialization.Metadata;
            using Microsoft.Extensions.DependencyInjection;

            [JsonSourceGenerationOptions(JsonSerializerDefaults.Web, IncludeFields = true)]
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
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLambdaAssignsTypeInfoResolver()
    {
        return AnalyzerTestRunner.VerifyAsync<JsonContextHttpOptionsAnalyzer>("""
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
                        options.SerializerOptions.TypeInfoResolver = {|E128431:AppContext.Default|});
                }
            }
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAttributeSetsExplicitCamelCaseNaming()
    {
        return AnalyzerTestRunner.VerifyAsync<JsonContextHttpOptionsAnalyzer>("""
            #nullable enable
            using System;
            using System.Text.Json;
            using System.Text.Json.Serialization;
            using System.Text.Json.Serialization.Metadata;
            using Microsoft.Extensions.DependencyInjection;

            [JsonSourceGenerationOptions(
                WriteIndented = true,
                PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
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
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAttributeUsesWebDefaults()
    {
        return AnalyzerTestRunner.VerifyAsync<JsonContextHttpOptionsAnalyzer>("""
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
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenContextIsNotRegisteredByConfigureHttpJsonOptions()
    {
        return AnalyzerTestRunner.VerifyAsync<JsonContextHttpOptionsAnalyzer>("""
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

            static class C
            {
                public static JsonSerializerOptions Options { get; } = new()
                {
                    TypeInfoResolver = AppContext.Default
                };
            }
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAmbientSerializerOptionsAreModified()
    {
        return AnalyzerTestRunner.VerifyAsync<JsonContextHttpOptionsAnalyzer>("""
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
                    {
                        options.SerializerOptions.PropertyNamingPolicy = null;
                        options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppContext.Default);
                    });
                }
            }
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLambdaParameterEscapesToAnotherCall()
    {
        return AnalyzerTestRunner.VerifyAsync<JsonContextHttpOptionsAnalyzer>("""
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
                    {
                        Use(options);
                        options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppContext.Default);
                    });
                }

                private static void Use(object value) { }
            }
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenConfigurationUsesMethodGroup()
    {
        return AnalyzerTestRunner.VerifyAsync<JsonContextHttpOptionsAnalyzer>("""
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

            static class C
            {
                public static void M(IServiceCollection services)
                {
                    services.ConfigureHttpJsonOptions(Configure);
                }

                private static void Configure(JsonOptions options) =>
                    options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppContext.Default);
            }
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenContextHasNoSerializableType()
    {
        return AnalyzerTestRunner.VerifyAsync<JsonContextHttpOptionsAnalyzer>("""
            #nullable enable
            using System;
            using System.Text.Json;
            using System.Text.Json.Serialization;
            using System.Text.Json.Serialization.Metadata;
            using Microsoft.Extensions.DependencyInjection;

            partial class AppContext : JsonSerializerContext
            {
                private AppContext() : base(new JsonSerializerOptions()) { }
                public static AppContext Default { get; } = new();
                protected override JsonSerializerOptions? GeneratedSerializerOptions => null;
                public override JsonTypeInfo? GetTypeInfo(Type type) => null;
            }

            static class C
            {
                public static void M(IServiceCollection services)
                {
                    services.ConfigureHttpJsonOptions(static options =>
                        options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppContext.Default));
                }
            }
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenConfigureHttpJsonOptionsIsUnavailable()
    {
        return AnalyzerTestRunner.VerifyAsync<JsonContextHttpOptionsAnalyzer>("""
            #nullable enable
            using System.Text.Json;
            using System.Text.Json.Serialization;
            using System.Text.Json.Serialization.Metadata;

            [JsonSerializable(typeof(Payload))]
            partial class AppContext : JsonSerializerContext
            {
                private AppContext() : base(new JsonSerializerOptions()) { }
                public static AppContext Default { get; } = new();
                protected override JsonSerializerOptions? GeneratedSerializerOptions => null;
                public override JsonTypeInfo? GetTypeInfo(System.Type type) => null;
            }

            sealed record Payload(string Name);

            static class C
            {
                public static JsonSerializerOptions Options { get; } = new()
                {
                    TypeInfoResolver = AppContext.Default
                };
            }
            """);
    }
}
