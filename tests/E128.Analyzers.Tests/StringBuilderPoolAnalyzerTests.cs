using System.IO;
using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class StringBuilderPoolAnalyzerTests
{
    // The rule depends on the Example pool type. Every positive case declares it, because the
    // analyzer must stay silent on a compilation that cannot use the suggested API.
    private const string PoolType = """
                                    namespace Example.Core.Text
                                    {
                                        public abstract class StringBuilderPool
                                        {
                                            public static StringBuilderPool Shared => null;
                                            public abstract System.Text.StringBuilder Rent();
                                            public abstract void Return(System.Text.StringBuilder builder);
                                        }
                                    }
                                    """;

    private static Task VerifyWithPoolAsync(string code, params DiagnosticResult[] expected)
    {
        return AnalyzerTestRunner.VerifyAsync<StringBuilderPoolAnalyzer>(code + PoolType, expected);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenBareStringBuilderAllocated()
    {
        return VerifyWithPoolAsync("""
                                   using System.Text;
                                   class C
                                   {
                                       void M()
                                       {
                                           var sb = {|E128081:new StringBuilder()|};
                                           sb.Append("hello");
                                           _ = sb.ToString();
                                       }
                                   }
                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenStringBuilderAllocatedWithCapacity()
    {
        return VerifyWithPoolAsync("""
                                   using System.Text;
                                   class C
                                   {
                                       void M()
                                       {
                                           var sb = {|E128081:new StringBuilder(1024)|};
                                           sb.Append("hello");
                                           _ = sb.ToString();
                                       }
                                   }
                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenImplicitObjectCreation()
    {
        return VerifyWithPoolAsync("""
                                   using System.Text;
                                   class C
                                   {
                                       void M()
                                       {
                                           StringBuilder sb = {|E128081:new(1024)|};
                                           sb.Append("hello");
                                           _ = sb.ToString();
                                       }
                                   }
                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoDiagnostic_WhenInsidePoolImplementation()
    {
        return AnalyzerTestRunner.VerifyAsync<StringBuilderPoolAnalyzer>("""
                                                                         using System.Text;
                                                                         namespace Example.Core.Text
                                                                         {
                                                                             class StringBuilderPool
                                                                             {
                                                                                 StringBuilder Create()
                                                                                 {
                                                                                     return new StringBuilder(100);
                                                                                 }
                                                                             }
                                                                         }
                                                                         """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Reports_WhenPoolTypeDeclaredInSourceAndReferences()
    {
        var references = await ReferenceAssemblies.Net.Net100.ResolveAsync(
            LanguageNames.CSharp,
            TestContext.Current.CancellationToken);

        var compilation = CSharpCompilation.Create(
            "PoolStub",
            [CSharpSyntaxTree.ParseText(PoolType, cancellationToken: TestContext.Current.CancellationToken)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        await using var stream = new MemoryStream();
        Assert.True(compilation.Emit(stream, cancellationToken: TestContext.Current.CancellationToken).Success);

        await AnalyzerTestRunner.VerifyAsync<StringBuilderPoolAnalyzer>(
            """
            using System.Text;
            class C
            {
                void M()
                {
                    var sb = {|E128081:new StringBuilder()|};
                    sb.Append("hello");
                    _ = sb.ToString();
                }
            }
            """ + PoolType,
            [],
            new AnalyzerTestOptions
            {
                AdditionalReferences = [MetadataReference.CreateFromImage(stream.ToArray())],
                SuppressedDiagnosticIds = ["CS0436"]
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoDiagnostic_WhenPoolTypeMissing()
    {
        return AnalyzerTestRunner.VerifyAsync<StringBuilderPoolAnalyzer>("""
                                                                         using System.Text;
                                                                         class C
                                                                         {
                                                                             void M()
                                                                             {
                                                                                 var sb = new StringBuilder();
                                                                                 sb.Append("hello");
                                                                                 _ = sb.ToString();
                                                                             }
                                                                         }
                                                                         """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoDiagnostic_WhenNoStringBuilder()
    {
        return AnalyzerTestRunner.VerifyAsync<StringBuilderPoolAnalyzer>("""
                                                                         using System.Collections.Generic;
                                                                         class C
                                                                         {
                                                                             void M()
                                                                             {
                                                                                 var list = new List<int>();
                                                                             }
                                                                         }
                                                                         """);
    }
}
