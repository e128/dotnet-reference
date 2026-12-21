using System.Threading.Tasks;
using E128.Analyzers.Design;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BoundOptionsPropertyTypeAnalyzerTests
{
    private const string Stubs = """
        using System;
        using System.Collections.Generic;
        using System.ComponentModel;
        using Microsoft.Extensions.DependencyInjection;

        namespace Microsoft.Extensions.Configuration
        {
            public interface IConfiguration { }
        }

        namespace Microsoft.Extensions.Options
        {
            public class OptionsBuilder<T> where T : class { }
        }

        namespace Microsoft.Extensions.DependencyInjection
        {
            public interface IServiceCollection { }

            public static class OptionsBuilderConfigurationExtensions
            {
                public static Microsoft.Extensions.Options.OptionsBuilder<T> Bind<T>(
                    this Microsoft.Extensions.Options.OptionsBuilder<T> builder,
                    Microsoft.Extensions.Configuration.IConfiguration config) where T : class
                {
                    return builder;
                }

                public static Microsoft.Extensions.Options.OptionsBuilder<T> BindConfiguration<T>(
                    this Microsoft.Extensions.Options.OptionsBuilder<T> builder,
                    string section) where T : class
                {
                    return builder;
                }
            }

            public static class OptionsConfigurationServiceCollectionExtensions
            {
                public static IServiceCollection Configure<T>(
                    this IServiceCollection services,
                    Microsoft.Extensions.Configuration.IConfiguration config) where T : class
                {
                    return services;
                }
            }
        }

        """;

    private const string UnconvertibleStruct = """
        public readonly struct ByteSize
        {
            public ByteSize(long bytes) => Bytes = bytes;

            public long Bytes { get; }
        }
        """;

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenBindTargetsAnUnconvertibleStruct()
    {
        return AnalyzerTestRunner.VerifyAsync<BoundOptionsPropertyTypeAnalyzer>(Stubs + """
            class Setup
            {
                void Configure(Microsoft.Extensions.Configuration.IConfiguration config)
                {
                    new Microsoft.Extensions.Options.OptionsBuilder<MyOptions>().Bind(config);
                }
            }

            public class MyOptions
            {
                public ByteSize {|E128421:MaxImageBytes|} { get; set; }
            }

            """ + UnconvertibleStruct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenBindConfigurationTargetsAnUnconvertibleStruct()
    {
        return AnalyzerTestRunner.VerifyAsync<BoundOptionsPropertyTypeAnalyzer>(Stubs + """
            class Setup
            {
                void Configure()
                {
                    new Microsoft.Extensions.Options.OptionsBuilder<MyOptions>().BindConfiguration("My");
                }
            }

            public class MyOptions
            {
                public ByteSize {|E128421:MaxImageBytes|} { get; set; }
            }

            """ + UnconvertibleStruct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenConfigureTargetsAnUnconvertibleStruct()
    {
        return AnalyzerTestRunner.VerifyAsync<BoundOptionsPropertyTypeAnalyzer>(Stubs + """
            class Setup
            {
                void Configure(IServiceCollection services, Microsoft.Extensions.Configuration.IConfiguration config)
                {
                    services.Configure<MyOptions>(config);
                }
            }

            public class MyOptions
            {
                public ByteSize {|E128421:MaxImageBytes|} { get; set; }
            }

            """ + UnconvertibleStruct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThePropertyTypeIsNullableOfAnUnconvertibleStruct()
    {
        return AnalyzerTestRunner.VerifyAsync<BoundOptionsPropertyTypeAnalyzer>(Stubs + """
            class Setup
            {
                void Configure(Microsoft.Extensions.Configuration.IConfiguration config)
                {
                    new Microsoft.Extensions.Options.OptionsBuilder<MyOptions>().Bind(config);
                }
            }

            public class MyOptions
            {
                public ByteSize? {|E128421:MaxImageBytes|} { get; set; }
            }

            """ + UnconvertibleStruct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheCustomClassHasNoPublicConstructor()
    {
        return AnalyzerTestRunner.VerifyAsync<BoundOptionsPropertyTypeAnalyzer>(Stubs + """
            class Setup
            {
                void Configure(Microsoft.Extensions.Configuration.IConfiguration config)
                {
                    new Microsoft.Extensions.Options.OptionsBuilder<MyOptions>().Bind(config);
                }
            }

            public class MyOptions
            {
                public SealedChoice {|E128421:Choice|} { get; set; }
            }

            public sealed class SealedChoice
            {
                private SealedChoice() { }

                public string Name { get; } = string.Empty;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_OnceForAPropertyWhenTheTypeIsBoundTwice()
    {
        return AnalyzerTestRunner.VerifyAsync<BoundOptionsPropertyTypeAnalyzer>(Stubs + """
            class Setup
            {
                void Configure(Microsoft.Extensions.Configuration.IConfiguration config)
                {
                    new Microsoft.Extensions.Options.OptionsBuilder<MyOptions>().Bind(config);
                    new Microsoft.Extensions.Options.OptionsBuilder<MyOptions>().BindConfiguration("My");
                }
            }

            public class MyOptions
            {
                public ByteSize {|E128421:MaxImageBytes|} { get; set; }
            }

            """ + UnconvertibleStruct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenThePropertyTypeIsASupportedScalar()
    {
        return AnalyzerTestRunner.VerifyAsync<BoundOptionsPropertyTypeAnalyzer>(Stubs + """
            class Setup
            {
                void Configure(Microsoft.Extensions.Configuration.IConfiguration config)
                {
                    new Microsoft.Extensions.Options.OptionsBuilder<MyOptions>().Bind(config);
                }
            }

            public enum Mode { Fast, Slow }

            public class MyOptions
            {
                public bool Enabled { get; set; }
                public char Separator { get; set; }
                public byte Count { get; set; }
                public int Size { get; set; }
                public long Limit { get; set; }
                public double Ratio { get; set; }
                public decimal Cost { get; set; }
                public string Name { get; set; } = string.Empty;
                public Mode Mode { get; set; }
                public Mode? OptionalMode { get; set; }
                public int? OptionalSize { get; set; }
                public DateTime When { get; set; }
                public DateTimeOffset Offset { get; set; }
                public TimeSpan Span { get; set; }
                public Guid Id { get; set; }
                public Uri Endpoint { get; set; } = new("https://example.com");
                public int[] Values { get; set; } = [];
                public List<string> Names { get; set; } = [];
                public Dictionary<string, int> Map { get; set; } = [];
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCustomTypeHasPublicSettableProperties()
    {
        return AnalyzerTestRunner.VerifyAsync<BoundOptionsPropertyTypeAnalyzer>(Stubs + """
            class Setup
            {
                void Configure(Microsoft.Extensions.Configuration.IConfiguration config)
                {
                    new Microsoft.Extensions.Options.OptionsBuilder<MyOptions>().Bind(config);
                }
            }

            public class MyOptions
            {
                public Limits Limits { get; set; } = new();
            }

            public class Limits
            {
                public int Maximum { get; set; }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCustomTypeHasATypeConverterAttribute()
    {
        return AnalyzerTestRunner.VerifyAsync<BoundOptionsPropertyTypeAnalyzer>(Stubs + """
            class Setup
            {
                void Configure(Microsoft.Extensions.Configuration.IConfiguration config)
                {
                    new Microsoft.Extensions.Options.OptionsBuilder<MyOptions>().Bind(config);
                }
            }

            public class MyOptions
            {
                public ByteSize MaxImageBytes { get; set; }
            }

            [TypeConverter(typeof(BytesConverter))]
            public readonly struct ByteSize
            {
                public long Bytes { get; }
            }

            public sealed class BytesConverter : TypeConverter { }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCustomTypeInheritsATypeConverterAttribute()
    {
        return AnalyzerTestRunner.VerifyAsync<BoundOptionsPropertyTypeAnalyzer>(Stubs + """
            class Setup
            {
                void Configure(Microsoft.Extensions.Configuration.IConfiguration config)
                {
                    new Microsoft.Extensions.Options.OptionsBuilder<MyOptions>().Bind(config);
                }
            }

            public class MyOptions
            {
                public DerivedBytes MaxImageBytes { get; set; }
            }

            [TypeConverter(typeof(BytesConverter))]
            public class ByteSize
            {
                public long Bytes { get; }
            }

            public sealed class DerivedBytes : ByteSize { }

            public sealed class BytesConverter : TypeConverter { }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCustomTypeIsARecordWithAPrimaryConstructor()
    {
        return AnalyzerTestRunner.VerifyAsync<BoundOptionsPropertyTypeAnalyzer>(Stubs + """
            class Setup
            {
                void Configure(Microsoft.Extensions.Configuration.IConfiguration config)
                {
                    new Microsoft.Extensions.Options.OptionsBuilder<MyOptions>().Bind(config);
                }
            }

            public class MyOptions
            {
                public Limits Limits { get; set; } = new(10);
            }

            public sealed record Limits(int Maximum);
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCustomClassHasAPublicParameterizedConstructor()
    {
        return AnalyzerTestRunner.VerifyAsync<BoundOptionsPropertyTypeAnalyzer>(Stubs + """
            class Setup
            {
                void Configure(Microsoft.Extensions.Configuration.IConfiguration config)
                {
                    new Microsoft.Extensions.Options.OptionsBuilder<MyOptions>().Bind(config);
                }
            }

            public class MyOptions
            {
                public Limits Limits { get; set; } = new(10);
            }

            public sealed class Limits
            {
                public Limits(int maximum) => Maximum = maximum;

                public int Maximum { get; }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenThePropertyTypeComesFromTheFramework()
    {
        return AnalyzerTestRunner.VerifyAsync<BoundOptionsPropertyTypeAnalyzer>(Stubs + """
            class Setup
            {
                void Configure(Microsoft.Extensions.Configuration.IConfiguration config)
                {
                    new Microsoft.Extensions.Options.OptionsBuilder<MyOptions>().Bind(config);
                }
            }

            public class MyOptions
            {
                public System.Version Version { get; set; } = new(1, 0);
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenThePropertyHasNoPublicSetter()
    {
        return AnalyzerTestRunner.VerifyAsync<BoundOptionsPropertyTypeAnalyzer>(Stubs + """
            class Setup
            {
                void Configure(Microsoft.Extensions.Configuration.IConfiguration config)
                {
                    new Microsoft.Extensions.Options.OptionsBuilder<MyOptions>().Bind(config);
                }
            }

            public class MyOptions
            {
                public ByteSize MaxImageBytes { get; }
            }

            """ + UnconvertibleStruct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenThePropertyIsStaticOrIndexed()
    {
        return AnalyzerTestRunner.VerifyAsync<BoundOptionsPropertyTypeAnalyzer>(Stubs + """
            class Setup
            {
                void Configure(Microsoft.Extensions.Configuration.IConfiguration config)
                {
                    new Microsoft.Extensions.Options.OptionsBuilder<MyOptions>().Bind(config);
                }
            }

            public class MyOptions
            {
                public static ByteSize Shared { get; set; }

                public ByteSize this[int index]
                {
                    get => default;
                    set { }
                }
            }

            """ + UnconvertibleStruct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheTypeIsNotBound()
    {
        return AnalyzerTestRunner.VerifyAsync<BoundOptionsPropertyTypeAnalyzer>("""
            public class MyOptions
            {
                public ByteSize MaxImageBytes { get; set; }
            }

            public readonly struct ByteSize
            {
                public long Bytes { get; }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBindReceiverIsNotAnOptionsBuilder()
    {
        return AnalyzerTestRunner.VerifyAsync<BoundOptionsPropertyTypeAnalyzer>(Stubs + """
            public sealed class Other
            {
                public Other Bind(Microsoft.Extensions.Configuration.IConfiguration config) => this;
            }

            class Setup
            {
                void Configure(Microsoft.Extensions.Configuration.IConfiguration config)
                {
                    new Other().Bind(config);
                }
            }

            public class MyOptions
            {
                public ByteSize MaxImageBytes { get; set; }
            }

            """ + UnconvertibleStruct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenThePropertyTypeIsACollectionOfAnUnconvertibleType()
    {
        return AnalyzerTestRunner.VerifyAsync<BoundOptionsPropertyTypeAnalyzer>(Stubs + """
            class Setup
            {
                void Configure(Microsoft.Extensions.Configuration.IConfiguration config)
                {
                    new Microsoft.Extensions.Options.OptionsBuilder<MyOptions>().Bind(config);
                }
            }

            public class MyOptions
            {
                public ByteSize[] Sizes { get; set; } = [];
            }

            """ + UnconvertibleStruct);
    }
}
