using System.Threading.Tasks;
using E128.Analyzers.Design;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class NullableErrorTupleAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<NullableErrorTupleAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTaskTupleCarriesNullableErrorString()
    {
        return VerifyAsync("""
            #nullable enable
            using System.Threading.Tasks;

            class Test
            {
                public Task<(string? Value, string? Error)> {|E128365:ExtractTextAsync|}()
                {
                    return Task.FromResult<(string?, string?)>((null, "failed"));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSynchronousTupleCarriesNullableErrorString()
    {
        return VerifyAsync("""
            #nullable enable
            class Test
            {
                public (string? Value, string? Error) {|E128365:Parse|}()
                {
                    return (null, "failed");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenValueTaskTupleCarriesNullableErrorString()
    {
        return VerifyAsync("""
            #nullable enable
            using System.Threading.Tasks;

            class Test
            {
                public ValueTask<(string? Value, string? Error)> {|E128365:LoadAsync|}()
                {
                    return ValueTask.FromResult<(string?, string?)>((null, "failed"));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenPropertyCarriesNullableErrorString()
    {
        return VerifyAsync("""
            #nullable enable
            class Test
            {
                public (string? Value, string? Error) {|E128365:State|} => (null, "failed");
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLocalFunctionCarriesNullableErrorString()
    {
        return VerifyAsync("""
            #nullable enable
            class Test
            {
                public void Run()
                {
                    (string? Value, string? Error) Parse() => (null, "failed");
                    _ = Parse();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenErrorElementIsFirst()
    {
        return VerifyAsync("""
            #nullable enable
            class Test
            {
                public (string? Error, string? Value) {|E128365:Parse|}()
                {
                    return ("failed", null);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenErrorStringIsNotNullable()
    {
        return VerifyAsync("""
            #nullable enable
            class Test
            {
                public (string Value, string Error) Parse()
                {
                    return (string.Empty, string.Empty);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenNullableStringIsNotNamedError()
    {
        return VerifyAsync("""
            #nullable enable
            class Test
            {
                public (string? Value, string? Message) Parse()
                {
                    return (null, "failed");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenErrorElementIsNotAString()
    {
        return VerifyAsync("""
            #nullable enable
            class Test
            {
                public (string Value, int? Error) Parse()
                {
                    return (string.Empty, 1);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenReturnTypeIsAResultType()
    {
        return VerifyAsync("""
            #nullable enable
            readonly record struct Result<T>(T Value, string? Error);

            class Test
            {
                public Result<string> Parse() => new(string.Empty, null);
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMethodIsAnOverride()
    {
        return VerifyAsync("""
            #nullable enable
            abstract class Base
            {
                public abstract (string? Value, string? Error) {|E128365:Parse|}();
            }

            class Derived : Base
            {
                public override (string? Value, string? Error) Parse() => (null, "failed");
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMethodIsAnExplicitInterfaceImplementation()
    {
        return VerifyAsync("""
            #nullable enable
            interface IParser
            {
                (string? Value, string? Error) {|E128365:Parse|}();
            }

            class Parser : IParser
            {
                (string? Value, string? Error) IParser.Parse() => (null, "failed");
            }
            """);
    }
}
