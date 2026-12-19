using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ManualSpanElementwiseUnaryMathWideningTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<ManualSpanElementwiseAnalyzer, ManualSpanElementwiseCodeFixProvider>(
            "using System;\n\n" + TestStubs.TensorPrimitives + "\n\n" + source,
            "using System;\nusing System.Numerics.Tensors;\n\n" + TestStubs.TensorPrimitives + "\n\n" + fixedCode);
    }

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<ManualSpanElementwiseAnalyzer>(
            "using System;\n\n" + TestStubs.TensorPrimitives + "\n\n" + code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ReportsUnaryMathLoop()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(float[] source, float[] destination)
                               {
                                   {|E128255:for (var i = 0; i < source.Length; i++)
                                   {
                                       destination[i] = MathF.Asin(source[i]);
                                   }|}
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_ReplacesAsinLoopWithTensorPrimitives()
    {
        return VerifyFixAsync(
            """
            class C
            {
                void M(float[] source, float[] destination)
                {
                    {|E128255:for (var i = 0; i < source.Length; i++)
                    {
                        destination[i] = MathF.Asin(source[i]);
                    }|}
                }
            }
            """,
            """
            class C
            {
                void M(float[] source, float[] destination)
                {
                    TensorPrimitives.Asin(source, destination);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_ReplacesRoundLoopWithDigitsAndDefaultMode()
    {
        return VerifyFixAsync(
            """
            class C
            {
                void M(double[] source, double[] destination)
                {
                    {|E128255:for (var i = 0; i < source.Length; i++)
                    {
                        destination[i] = Math.Round(source[i], 2);
                    }|}
                }
            }
            """,
            """
            class C
            {
                void M(double[] source, double[] destination)
                {
                    TensorPrimitives.Round(source, 2, MidpointRounding.ToEven, destination);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_ReplacesSingleArgumentRoundLoop()
    {
        return VerifyFixAsync(
            """
            class C
            {
                void M(float[] source, float[] destination)
                {
                    {|E128255:for (var i = 0; i < source.Length; i++)
                    {
                        destination[i] = MathF.Round(source[i]);
                    }|}
                }
            }
            """,
            """
            class C
            {
                void M(float[] source, float[] destination)
                {
                    TensorPrimitives.Round(source, destination);
                }
            }
            """);
    }
}
