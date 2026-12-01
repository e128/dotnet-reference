using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ManualSpanElementwiseCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<ManualSpanElementwiseAnalyzer, ManualSpanElementwiseCodeFixProvider>(
            "using System;\n\n" + TestStubs.TensorPrimitives + "\n\n" + source,
            "using System;\nusing System.Numerics.Tensors;\n\n" + TestStubs.TensorPrimitives + "\n\n" + fixedCode);
    }

    private static Task VerifyNoFixAsync(string source)
    {
        return CodeFixTestRunner.NoFixAsync<ManualSpanElementwiseAnalyzer, ManualSpanElementwiseCodeFixProvider>(
            "using System;\n\n" + TestStubs.TensorPrimitives + "\n\n" + source);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_ReplacesTheAddLoopWithTensorPrimitives()
    {
        return VerifyFixAsync(
            """
            class C
            {
                void Add(float[] a, float[] b, float[] destination)
                {
                    {|E128255:for (var i = 0; i < a.Length; i++)
                    {
                        destination[i] = a[i] + b[i];
                    }|}
                }
            }
            """,
            """
            class C
            {
                void Add(float[] a, float[] b, float[] destination)
                {
                    TensorPrimitives.Add(a, b.AsSpan(0, a.Length), destination);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAllInputsAreSpansWithUnknownOverlap()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                void Multiply(ReadOnlySpan<double> a, ReadOnlySpan<double> b, Span<double> destination)
                {
                    {|E128255:for (var i = 0; i < b.Length; i++)
                    {
                        destination[i] = a[i] * b[i];
                    }|}
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAnArrayAndASpanFeedASpanDestination()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                void Add(float[] a, ReadOnlySpan<float> b, Span<float> destination)
                {
                    {|E128255:for (var i = 0; i < a.Length; i++)
                    {
                        destination[i] = a[i] + b[i];
                    }|}
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheDestinationPartiallyOverlapsASource()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                void Add(float[] buffer, float[] b)
                {
                    var a = buffer.AsSpan(0, buffer.Length - 1);
                    var destination = buffer.AsSpan(1);
                    {|E128255:for (var i = 0; i < a.Length; i++)
                    {
                        destination[i] = a[i] + b[i];
                    }|}
                }
            }
            """);
    }
}
