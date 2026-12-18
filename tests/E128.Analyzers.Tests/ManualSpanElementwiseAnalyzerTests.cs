using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ManualSpanElementwiseAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<ManualSpanElementwiseAnalyzer>(
            "using System;\n\n" + TestStubs.TensorPrimitives + "\n\n" + code);
    }

    private const string RealShapeTensorPrimitives =
        """
        namespace System.Numerics.Tensors
        {
            public static class TensorPrimitives
            {
                public static void Add(ReadOnlySpan<float> x, ReadOnlySpan<float> y, Span<float> destination)
                {
                }

                public static void Add<T>(ReadOnlySpan<T> x, ReadOnlySpan<T> y, Span<T> destination)
                    where T : IAdditionOperators<T, T, T>, IAdditiveIdentity<T, T>
                {
                }

                public static void Multiply(ReadOnlySpan<float> x, ReadOnlySpan<float> y, Span<float> destination)
                {
                }

                public static void Multiply<T>(ReadOnlySpan<T> x, ReadOnlySpan<T> y, Span<T> destination)
                    where T : IMultiplyOperators<T, T, T>, IMultiplicativeIdentity<T, T>
                {
                }
            }
        }
        """;

    private static Task VerifyWithoutStubAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<ManualSpanElementwiseAnalyzer>(code);
    }

    private static Task VerifyRealShapeAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<ManualSpanElementwiseAnalyzer>(
            "using System;\n\n" + RealShapeTensorPrimitives + "\n\n" + code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenADoubleLoopMatchesOnlyTheGenericOverload()
    {
        return VerifyRealShapeAsync("""
                                    class C
                                    {
                                        void Add(double[] a, double[] b, double[] destination)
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
    public Task Silent_WhenAnIntLoopMatchesTheGenericOverload()
    {
        return VerifyRealShapeAsync("""
                                    class C
                                    {
                                        void Add(int[] a, int[] b, int[] destination)
                                        {
                                            for (var i = 0; i < a.Length; i++)
                                            {
                                                destination[i] = a[i] + b[i];
                                            }
                                        }
                                    }
                                    """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenALoopAddsTwoFloatArrays()
    {
        return VerifyAsync("""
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
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenALoopMultipliesTwoDoubleSpans()
    {
        return VerifyAsync("""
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
    public Task Silent_WhenTheTensorTypeIsMissing()
    {
        return VerifyWithoutStubAsync("""
                                      class C
                                      {
                                          void Add(float[] a, float[] b, float[] destination)
                                          {
                                              for (var i = 0; i < a.Length; i++)
                                              {
                                                  destination[i] = a[i] + b[i];
                                              }
                                          }
                                      }
                                      """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheElementTypeIsInt()
    {
        return VerifyAsync("""
                           class C
                           {
                               void Add(int[] a, int[] b, int[] destination)
                               {
                                   for (var i = 0; i < a.Length; i++)
                                   {
                                       destination[i] = a[i] + b[i];
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBoundIsTheDestinationLength()
    {
        return VerifyAsync("""
                           class C
                           {
                               void Add(float[] a, float[] b, float[] destination)
                               {
                                   for (var i = 0; i < destination.Length; i++)
                                   {
                                       destination[i] = a[i] + b[i];
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBodyHasASecondStatement()
    {
        return VerifyAsync("""
                           class C
                           {
                               void Add(float[] a, float[] b, float[] destination)
                               {
                                   var count = 0;
                                   for (var i = 0; i < a.Length; i++)
                                   {
                                       destination[i] = a[i] + b[i];
                                       count++;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheSourceIndexIsOffset()
    {
        return VerifyAsync("""
                           class C
                           {
                               void Add(float[] a, float[] b, float[] destination)
                               {
                                   for (var i = 0; i < a.Length; i++)
                                   {
                                       destination[i] = a[i + 1] + b[i];
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheRightOperandIsAConstant()
    {
        return VerifyAsync("""
                           class C
                           {
                               void Add(float[] a, float[] destination)
                               {
                                   for (var i = 0; i < a.Length; i++)
                                   {
                                       destination[i] = a[i] + 2f;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheDestinationIsAList()
    {
        return VerifyAsync("""
                           class C
                           {
                               void Add(float[] a, float[] b, System.Collections.Generic.List<float> destination)
                               {
                                   for (var i = 0; i < a.Length; i++)
                                   {
                                       destination[i] = a[i] + b[i];
                                   }
                               }
                           }
                           """);
    }

    private const string WidenedPrimitivesSource =
        """
        class C
        {
            private float _min = -1f;
            private float _max = 1f;

            void Divide(float[] a, float[] b, float[] destination)
            {
                {|E128255:for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = a[i] / b[i];
                }|}
            }

            void Remainder(float[] a, float[] b, float[] destination)
            {
                {|E128255:for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = a[i] % b[i];
                }|}
            }

            void Increment(float[] a, float[] destination)
            {
                {|E128255:for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = a[i] + 1f;
                }|}
            }

            void Decrement(double[] a, double[] destination)
            {
                {|E128255:for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = a[i] - 1d;
                }|}
            }

            void Clamp(float[] a, float[] destination, float min, float max)
            {
                {|E128255:for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = Math.Clamp(a[i], min, max);
                }|}
            }

            void FieldClamp(float[] a, float[] destination)
            {
                {|E128255:for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = Math.Clamp(a[i], this._min, this._max);
                }|}
            }

            void MutatingClampBound(float[] a, float[] destination, float min, float max)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = Math.Clamp(a[i], min++, max);
                }
            }

            void LeadingZero(uint[] a, uint[] destination)
            {
                {|E128255:for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = (uint)System.Numerics.BitOperations.LeadingZeroCount(a[i]);
                }|}
            }

            void Convert(int[] destination, float[] a)
            {
                {|E128255:for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = (int)a[i];
                }|}
            }

            void IsNaN(float[] a, bool[] destination)
            {
                {|E128255:for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = float.IsNaN(a[i]);
                }|}
            }

            void IsPow2(int[] a, bool[] destination)
            {
                {|E128255:for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = System.Numerics.BitOperations.IsPow2(a[i]);
                }|}
            }

            void SoftMax(float[] a, float[] destination, float sum)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = MathF.Exp(a[i]) / sum;
                }
            }

            void DivRem(float[] a, float[] b, float[] q, float[] r)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    q[i] = a[i] / b[i];
                    r[i] = a[i] % b[i];
                }
            }
        }
        """;

    [Fact]
    [Trait("Category", "CI")]
    public Task ManualSpanElementwiseAnalyzer_WidenedPrimitives_ReportOrRefuse()
    {
        return VerifyAsync(WidenedPrimitivesSource);
    }
}
