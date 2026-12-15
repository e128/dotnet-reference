using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class GrpcMetadataKeyCasingAnalyzerTests
{
    private const string GrpcStub = """
        namespace Grpc.Core
        {
            public sealed class Metadata
            {
                public sealed class Entry
                {
                    public Entry(string key, string value)
                    {
                    }

                    public Entry(string key, byte[] valueBytes)
                    {
                    }
                }
            }
        }
        """;

    private static Task VerifyAsync(string source)
    {
        return AnalyzerTestRunner.VerifyAsync<GrpcMetadataKeyCasingAnalyzer>(source + "\n" + GrpcStub);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheKeyLiteralHasUppercaseLetters()
    {
        return VerifyAsync("""
            using Grpc.Core;

            class C
            {
                Metadata.Entry M()
                {
                    return new Metadata.Entry({|E128373:"Trace-Id"|}, "value");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheEntryIsTargetTyped()
    {
        return VerifyAsync("""
            using Grpc.Core;

            class C
            {
                Metadata.Entry M()
                {
                    Metadata.Entry entry = new({|E128373:"x-Request"|}, "value");
                    return entry;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheKeyIsANamedArgument()
    {
        return VerifyAsync("""
            using Grpc.Core;

            class C
            {
                Metadata.Entry M()
                {
                    return new Metadata.Entry(value: "value", key: {|E128373:"Trace-Id"|});
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheUppercaseLiteralIsTheNamedValueArgument()
    {
        return VerifyAsync("""
            using Grpc.Core;

            class C
            {
                Metadata.Entry M()
                {
                    return new Metadata.Entry(value: "AbC", key: "trace-id");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheKeyLiteralIsLowercase()
    {
        return VerifyAsync("""
            using Grpc.Core;

            class C
            {
                Metadata.Entry M()
                {
                    return new Metadata.Entry("trace-id", "Value");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheKeyIsNotALiteral()
    {
        return VerifyAsync("""
            using Grpc.Core;

            class C
            {
                Metadata.Entry M(string key)
                {
                    return new Metadata.Entry(key, "value");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheValueIsAByteArray()
    {
        return VerifyAsync("""
            using Grpc.Core;

            class C
            {
                Metadata.Entry M()
                {
                    return new Metadata.Entry("Trace-Id", new byte[1]);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForAnotherTypeNamedEntry()
    {
        return AnalyzerTestRunner.VerifyAsync<GrpcMetadataKeyCasingAnalyzer>("""
            class Entry
            {
                public Entry(string key, string value)
                {
                }
            }

            class C
            {
                Entry M()
                {
                    return new Entry("Trace-Id", "value");
                }
            }
            """ + "\n" + GrpcStub);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCompilationHasNoGrpcMetadata()
    {
        return AnalyzerTestRunner.VerifyAsync<GrpcMetadataKeyCasingAnalyzer>("""
            class Entry
            {
                public Entry(string key, string value)
                {
                }
            }

            class C
            {
                Entry M()
                {
                    return new Entry("Trace-Id", "value");
                }
            }
            """);
    }
}
