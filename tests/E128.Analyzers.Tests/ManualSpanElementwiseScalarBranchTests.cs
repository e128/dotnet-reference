using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ManualSpanElementwiseScalarBranchTests
{
    private const string RealShapeTensorPrimitives =
        """
        namespace System.Numerics.Tensors
        {
            public static class TensorPrimitives
            {
                public static void Add(ReadOnlySpan<float> x, ReadOnlySpan<float> y, Span<float> destination)
                {
                }

                public static void Multiply(ReadOnlySpan<float> x, ReadOnlySpan<float> y, Span<float> destination)
                {
                }
            }
        }
        """;

    private const string MissingOperationSource =
        """
        class C
        {
            void Increment(float[] a, float[] destination)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = a[i] + 1f;
                }
            }

            void Decrement(float[] a, float[] destination)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = a[i] - 1f;
                }
            }

            void Clamp(float[] a, float[] destination, float min, float max)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = Math.Clamp(a[i], min, max);
                }
            }

            void Convert(int[] destination, float[] a)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = (int)a[i];
                }
            }

            void IsNaN(bool[] destination, float[] a)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = float.IsNaN(a[i]);
                }
            }

            void IsPow2(bool[] destination, int[] a)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = System.Numerics.BitOperations.IsPow2(a[i]);
                }
            }

            void LeadingZero(uint[] a, uint[] destination)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = (uint)System.Numerics.BitOperations.LeadingZeroCount(a[i]);
                }
            }
        }
        """;

    private const string ScalarShapesSource =
        """
        class C
        {
            private float _min = -1f;
            private float[] _values = Array.Empty<float>();

            private float Min => 0f;

            private float[] MinArray => _values;

            private float[] GetArray() => _values;

            private float GetMin() => _min;

            void ScalarShapes(
                float[] a,
                float[] b,
                float[] destination,
                bool[] flags,
                float min,
                float max,
                int j)
            {
                {|E128255:for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = Math.Clamp(a[i], -min, max);
                }|}

                {|E128255:for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = Math.Clamp(a[i], 0f, 1f);
                }|}

                var localMin = min;
                {|E128255:for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = Math.Clamp(a[i], localMin, max);
                }|}

                {|E128255:for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = Math.Clamp(a[i], _min, max);
                }|}

                {|E128255:for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = a[i] + _values[i];
                }|}

                var source = a;
                {|E128255:for (var i = 0; i < source.Length; i++)
                {
                    destination[i] = source[i] + a[i];
                }|}

                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = Math.Clamp(a[i], b[0], max);
                }

                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = Math.Clamp(a[i], GetMin(), max);
                }

                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = Math.Clamp(a[i], min = 1f, max);
                }

                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = Math.Clamp(a[i], ++min, max);
                }

                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = Math.Clamp(a[i], --min, max);
                }

                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = Math.Clamp(a[i], min, max--);
                }

                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = Math.Clamp(a[i], i, max);
                }

                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = Math.Clamp(a[i], Min, max);
                }

                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = Math.Clamp(a[i], this.Min, max);
                }

                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = a[i] + GetArray()[i];
                }

                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = a[i] + MinArray[i];
                }

                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = a[i] + b[j];
                }

                for (var i = 0; i < a.Length; i++)
                {
                    flags[i] = a[i] > b[i];
                }

                double[] wide = new double[a.Length];
                for (var i = 0; i < a.Length; i++)
                {
                    wide[i] = a[i] + 1f;
                }

                int[] ints = new int[a.Length];
                for (var i = 0; i < a.Length; i++)
                {
                    ints[i] = ints[i] + 1;
                }

                for (var i = 0; i < destination.Length; i++)
                {
                    destination[i] = a[i] + 1f;
                }

                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = a[i + 1] + 1f;
                }
            }
        }
        """;

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<ManualSpanElementwiseAnalyzer>(
            "using System;\n\n" + TestStubs.TensorPrimitives + "\n\n" + code);
    }

    private static Task VerifyRealShapeAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<ManualSpanElementwiseAnalyzer>(
            "using System;\n\n" + RealShapeTensorPrimitives + "\n\n" + code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTensorPrimitivesDeclaresNoMatchingOperation()
    {
        return VerifyRealShapeAsync(MissingOperationSource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_And_RefusesScalarShapesAndUnaryMismatches()
    {
        return VerifyAsync(ScalarShapesSource);
    }
}
