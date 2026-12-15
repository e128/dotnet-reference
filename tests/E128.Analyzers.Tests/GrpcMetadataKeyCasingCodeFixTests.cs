using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class GrpcMetadataKeyCasingCodeFixTests
{
    private const string GrpcStub = """
        namespace Grpc.Core
        {
            internal sealed class Metadata
            {
                internal sealed class Entry
                {
                    internal Entry(string key, string value)
                    {
                    }
                }
            }
        }
        """;

    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<GrpcMetadataKeyCasingAnalyzer, GrpcMetadataKeyCasingCodeFixProvider>(
            source + "\n" + GrpcStub,
            fixedCode + "\n" + GrpcStub,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task MixedCaseKey_FixedToLowercase()
    {
        return VerifyFixAsync(
            """
            using Grpc.Core;

            class C
            {
                Metadata.Entry M()
                {
                    return new Metadata.Entry({|E128373:"Trace-Id"|}, "Value");
                }
            }
            """,
            """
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
    public Task EscapedKey_FixedWithoutChangingTheValue()
    {
        return VerifyFixAsync(
            """
            using Grpc.Core;

            class C
            {
                Metadata.Entry M()
                {
                    return new Metadata.Entry({|E128373:"Trace\\tId"|}, "Value");
                }
            }
            """,
            """
            using Grpc.Core;

            class C
            {
                Metadata.Entry M()
                {
                    return new Metadata.Entry("trace\\tid", "Value");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task VerbatimKey_FixedToLowercase()
    {
        return VerifyFixAsync(
            """
            using Grpc.Core;

            class C
            {
                Metadata.Entry M()
                {
                    return new Metadata.Entry({|E128373:@"Trace-Id"|}, "Value");
                }
            }
            """,
            """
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
    public Task TargetTypedEntry_FixedToLowercase()
    {
        return VerifyFixAsync(
            """
            using Grpc.Core;

            class C
            {
                Metadata.Entry M()
                {
                    Metadata.Entry entry = new({|E128373:"X-REQUEST"|}, "value");
                    return entry;
                }
            }
            """,
            """
            using Grpc.Core;

            class C
            {
                Metadata.Entry M()
                {
                    Metadata.Entry entry = new("x-request", "value");
                    return entry;
                }
            }
            """);
    }
}
