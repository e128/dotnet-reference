using System.Threading.Tasks;
using E128.Analyzers.Design;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ByteSizeForDataSizeE128CodeFixTests
{
    // The rule and the fix both target Example.Core.Classes.ByteSize. A stub keeps the test off the
    // package and off the product assembly.
    private const string ByteSizeStub = """
                                        namespace Example.Core.Classes
                                        {
                                            public readonly struct ByteSize
                                            {
                                                public static ByteSize FromBytes(long bytes) => default;
                                            }
                                        }
                                        """;

    private static Task VerifyFixAsync(string source, string fixedCode, string? byteSizeStub = null)
    {
        var stub = byteSizeStub ?? ByteSizeStub;
        var test = new CSharpCodeFixTest<ByteSizeForDataSizeAnalyzer, ByteSizeForDataSizeCodeFixProvider, DefaultVerifier>
        {
            TestCode = source,
            FixedCode = fixedCode,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net100
        };
        test.TestState.Sources.Add(stub);
        test.FixedState.Sources.Add(stub);
        return test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PropertyIntToByteSize_Fixed()
    {
        return VerifyFixAsync(
            """
            class C
            {
                public int {|E128080:MaxSizeBytes|} { get; set; }
            }
            """,
            """
            using Example.Core.Classes;

            class C
            {
                public ByteSize MaxSizeBytes { get; set; }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task LocalWithTwoDeclarators_WrapsEveryInitializer()
    {
        // Both declarators share the rewritten type, so both initializers need the conversion.
        return VerifyFixAsync(
            """
            class C
            {
                void M()
                {
                    long {|E128080:maxBufferSize|} = 1, {|E128080:minBufferSize|} = 2;
                }
            }
            """,
            """
            using Example.Core.Classes;

            class C
            {
                void M()
                {
                    ByteSize maxBufferSize = Example.Core.Classes.ByteSize.FromBytes(1), minBufferSize = Example.Core.Classes.ByteSize.FromBytes(2);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task MovedByteSizeNamespace_ResolvesTheReferencedType()
    {
        // The type moved from Example.Core.Classes. The fix must use the type that
        // the compilation resolves, not the retired namespace.
        const string MovedStub = """
                                 namespace Example.Classes
                                 {
                                     public readonly struct ByteSize
                                     {
                                         public static ByteSize FromBytes(long bytes) => default;
                                     }
                                 }
                                 """;

        return VerifyFixAsync(
            """
            class C
            {
                void M()
                {
                    long {|E128080:maxBufferSize|} = 1;
                }
            }
            """,
            """
            using Example.Classes;

            class C
            {
                void M()
                {
                    ByteSize maxBufferSize = Example.Classes.ByteSize.FromBytes(1);
                }
            }
            """,
            MovedStub);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ParameterWithDefaultValue_OffersNoFix()
    {
        // A default value must stay a compile-time constant, and ByteSize.FromBytes is a method call,
        // so the fixed state keeps the diagnostic instead of gaining a rewritten parameter.
        return VerifyFixAsync(
            """
            class C
            {
                public void M(long {|E128080:MaxSizeBytes|} = 0) { }
            }
            """,
            """
            class C
            {
                public void M(long {|E128080:MaxSizeBytes|} = 0) { }
            }
            """);
    }
}
