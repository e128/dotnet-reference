using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class HttpJsonFastPathOptionsAnalyzerTests
{
    private const string Context = """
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

    private const string Usings = """
                                  #nullable enable
                                  using System;
                                  using System.Text.Encodings.Web;
                                  using System.Text.Json;
                                  using System.Text.Json.Serialization;
                                  using System.Text.Json.Serialization.Metadata;
                                  using Microsoft.Extensions.DependencyInjection;

                                  """;

    private static Task VerifyAsync(string body, ReferenceAssemblies? references = null)
    {
        return AnalyzerTestRunner.VerifyAsync<HttpJsonFastPathOptionsAnalyzer>(
            Usings + Context + "\n" + body,
            options: new AnalyzerTestOptions { References = references ?? TestReferences.Net100WithAspNetCore });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ConverterAdd_WithGeneratedContext_Fires()
    {
        return VerifyAsync("""
                           static class C
                           {
                               public static void M(IServiceCollection services)
                               {
                                   services.ConfigureHttpJsonOptions(static options =>
                                   {
                                       options.SerializerOptions.Encoder = null;
                                       options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppContext.Default);
                                       {|E128472:options.SerializerOptions.Converters.Add(new JsonStringEnumConverter())|};
                                   });
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ConverterInsert_WithResolverAssignment_Fires()
    {
        return VerifyAsync("""
                           static class C
                           {
                               public static void M(IServiceCollection services)
                               {
                                   services.ConfigureHttpJsonOptions(options =>
                                   {
                                       {|E128472:options.SerializerOptions.Converters.Insert(0, new JsonStringEnumConverter())|};
                                       options.SerializerOptions.TypeInfoResolver = AppContext.Default;
                                       options.SerializerOptions.Encoder = null;
                                   });
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task DefaultEncoderAlreadyBlocksFastPath_IsSilent()
    {
        return VerifyAsync("""
                           static class C
                           {
                               public static void M(IServiceCollection services)
                               {
                                   services.ConfigureHttpJsonOptions((options) =>
                                   {
                                       options.SerializerOptions.TypeInfoResolverChain.Add(AppContext.Default);
                                       options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
                                       options.SerializerOptions.Encoder = JavaScriptEncoder.Default;
                                   });
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NullEncoder_IsSilent()
    {
        return VerifyAsync("""
                           static class C
                           {
                               public static void M(IServiceCollection services)
                               {
                                   services.ConfigureHttpJsonOptions(static options =>
                                   {
                                       options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppContext.Default);
                                       options.SerializerOptions.Encoder = null;
                                   });
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CompatibleOptionEdits_AreSilent()
    {
        return VerifyAsync("""
                           static class C
                           {
                               public static void M(IServiceCollection services)
                               {
                                   services.ConfigureHttpJsonOptions(options =>
                                   {
                                       var indented = false;
                                       indented = true;
                                       options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppContext.Default);
                                       options.SerializerOptions.TypeInfoResolverChain.Add(new DefaultJsonTypeInfoResolver());
                                       options.SerializerOptions.Converters.Clear();
                                       options.SerializerOptions.WriteIndented = indented;
                                       options.SerializerOptions.TypeInfoResolverChain.Clear();
                                   });
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ConverterWithoutGeneratedContext_IsSilent()
    {
        return VerifyAsync("""
                           static class C
                           {
                               public static void M(IServiceCollection services)
                               {
                                   services.ConfigureHttpJsonOptions(static options =>
                                       options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ConverterOnUnrelatedOptions_IsSilent()
    {
        return VerifyAsync("""
                           static class C
                           {
                               public static void M(IServiceCollection services, JsonSerializerOptions other)
                               {
                                   services.ConfigureHttpJsonOptions(options =>
                                   {
                                       options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppContext.Default);
                                       other.Converters.Add(new JsonStringEnumConverter());
                                       other.Encoder = JavaScriptEncoder.Default;
                                   });
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task HandWrittenResolver_IsSilent()
    {
        return VerifyAsync("""
                           static class C
                           {
                               public static void M(IServiceCollection services)
                               {
                                   services.ConfigureHttpJsonOptions(options =>
                                   {
                                       options.SerializerOptions.TypeInfoResolver = new DefaultJsonTypeInfoResolver();
                                       options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
                                   });
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ConfigureOfHttpJsonOptions_Fires()
    {
        return VerifyAsync("""
                           static class C
                           {
                               public static void M(IServiceCollection services)
                               {
                                   services.Configure<Microsoft.AspNetCore.Http.Json.JsonOptions>(options =>
                                   {
                                       options.SerializerOptions.Encoder = null;
                                       options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppContext.Default);
                                       {|E128472:options.SerializerOptions.Converters.Add(new JsonStringEnumConverter())|};
                                   });
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ConfigureOfOtherOptions_IsSilent()
    {
        return VerifyAsync("""
                           sealed class Holder
                           {
                               public JsonSerializerOptions SerializerOptions { get; } = new();
                           }
                           static class C
                           {
                               public static void M(IServiceCollection services)
                               {
                                   services.Configure<Holder>(options =>
                                   {
                                       options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppContext.Default);
                                       options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
                                   });
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task MethodGroupArgument_IsSilent()
    {
        return VerifyAsync("""
                           static class C
                           {
                               public static void M(IServiceCollection services)
                               {
                                   services.ConfigureHttpJsonOptions(Configure);
                               }

                               private static void Configure(Microsoft.AspNetCore.Http.Json.JsonOptions options)
                               {
                                   options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppContext.Default);
                                   options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TwoParameterAndDetachedLambdas_AreSilent()
    {
        return VerifyAsync("""
                           static class C
                           {
                               public static void M(IServiceCollection services)
                               {
                                   services.AddOptions<Microsoft.AspNetCore.Http.Json.JsonOptions>().Configure<IServiceProvider>((options, provider) =>
                                   {
                                       options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppContext.Default);
                                       options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
                                   });

                                   Action<Microsoft.AspNetCore.Http.Json.JsonOptions> detached = options =>
                                   {
                                       options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppContext.Default);
                                       options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
                                   };
                                   services.ConfigureHttpJsonOptions(detached);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoAspNetCoreReference_IsSilent()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpJsonFastPathOptionsAnalyzer>("""
            using System.Text.Json;
            using System.Text.Json.Serialization;
            sealed class Options
            {
                public JsonSerializerOptions SerializerOptions { get; } = new();
            }
            static class C
            {
                static void ConfigureHttpJsonOptions(System.Action<Options> configure) => configure(new Options());

                public static void M()
                {
                    ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
                }
            }
            """);
    }
}
