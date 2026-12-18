using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ManualSpanElementwiseBranchCoverageTests
{
    private const string UnaryMismatchSource =
        """
        class C
        {
            sealed class FloatList
            {
                public int Length => 0;

                public float this[int index] => 0f;
            }

            sealed class IntList
            {
                public int Length => 0;

                public int this[int index] => 0;
            }

            static class Helper
            {
                public static float Clamp(float value, float min, float max) => value;

                public static bool IsNaN(float value) => false;

                public static uint LeadingZeroCount(float value) => 0;

                public static bool IsPow2(int value) => false;

                public static float Other(float value) => value;
            }

            sealed class InstanceHelper
            {
                public float Clamp(float value, float min, float max) => value;

                public uint LeadingZeroCount(float value) => 0;
            }

            void CastTargetMismatch(double[] destination, float[] a)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = (float)a[i];
                }
            }

            void CastDestinationNotIntegral(float[] destination, double[] a)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = (float)a[i];
                }
            }

            void CastLiteral(int[] destination)
            {
                for (var i = 0; i < destination.Length; i++)
                {
                    destination[i] = (int)1.5f;
                }
            }

            void CastListSource(int[] destination, FloatList a)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = (int)a[i];
                }
            }

            void CastIntSource(int[] destination, int[] a)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = (int)a[i];
                }
            }

            void CastUnsupportedPair(int[] destination, double[] a)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = (int)a[i];
                }
            }

            void IsNaNLiteral(bool[] destination)
            {
                for (var i = 0; i < destination.Length; i++)
                {
                    destination[i] = float.IsNaN(0f);
                }
            }

            void IsNaNOffset(bool[] destination, float[] a)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = float.IsNaN(a[i + 1]);
                }
            }

            void IsNaNIntSource(bool[] destination, int[] a)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = float.IsNaN(a[i]);
                }
            }

            void IsNaNWrongContainingType(bool[] destination, float[] a)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = double.IsNaN(a[i]);
                }
            }

            void IsNaNObjectDestination(object[] destination, float[] a)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = float.IsNaN(a[i]);
                }
            }

            void IsNaNListSource(bool[] destination, FloatList a)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = float.IsNaN(a[i]);
                }
            }

            void IsPow2Literal(bool[] destination)
            {
                for (var i = 0; i < destination.Length; i++)
                {
                    destination[i] = System.Numerics.BitOperations.IsPow2(0);
                }
            }

            void IsPow2ByteSource(bool[] destination, byte[] a)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = System.Numerics.BitOperations.IsPow2(a[i]);
                }
            }

            void IsPow2ObjectDestination(object[] destination, int[] a)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = System.Numerics.BitOperations.IsPow2(a[i]);
                }
            }

            void IsPow2UnsupportedElement(bool[] destination, long[] a)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = System.Numerics.BitOperations.IsPow2(a[i]);
                }
            }

            void IsPow2ListSource(bool[] destination, IntList a)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = System.Numerics.BitOperations.IsPow2(a[i]);
                }
            }

            void HelperCalls(
                float[] a,
                float[] destination,
                bool[] flags,
                uint[] counts,
                int[] ints,
                InstanceHelper helper)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = Helper.Clamp(a[i], 0f, 1f);
                }

                for (var i = 0; i < a.Length; i++)
                {
                    flags[i] = Helper.IsNaN(a[i]);
                }

                for (var i = 0; i < a.Length; i++)
                {
                    counts[i] = (uint)Helper.LeadingZeroCount(a[i]);
                }

                for (var i = 0; i < a.Length; i++)
                {
                    counts[i] = Helper.LeadingZeroCount(a[i]);
                }

                for (var i = 0; i < ints.Length; i++)
                {
                    flags[i] = Helper.IsPow2(ints[i]);
                }

                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = Helper.Other(a[i]);
                }

                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = helper.Clamp(a[i], 0f, 1f);
                }

                for (var i = 0; i < a.Length; i++)
                {
                    counts[i] = (uint)helper.LeadingZeroCount(a[i]);
                }

                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = a[i];
                }
            }

            void CastNonBitOperations(int[] destination, float[] a)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = (int)Math.Abs(a[i]);
                }
            }

            void CastIntegralDestinations(
                float[] a,
                sbyte[] sbytes,
                byte[] bytes,
                short[] shorts,
                ushort[] ushorts,
                uint[] uints,
                long[] longs,
                ulong[] ulongs)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    sbytes[i] = (sbyte)a[i];
                }

                for (var i = 0; i < a.Length; i++)
                {
                    bytes[i] = (byte)a[i];
                }

                for (var i = 0; i < a.Length; i++)
                {
                    shorts[i] = (short)a[i];
                }

                for (var i = 0; i < a.Length; i++)
                {
                    ushorts[i] = (ushort)a[i];
                }

                for (var i = 0; i < a.Length; i++)
                {
                    uints[i] = (uint)a[i];
                }

                for (var i = 0; i < a.Length; i++)
                {
                    longs[i] = (long)a[i];
                }

                for (var i = 0; i < a.Length; i++)
                {
                    ulongs[i] = (ulong)a[i];
                }
            }
        }
        """;

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<ManualSpanElementwiseAnalyzer>(
            "using System;\n\n" + TestStubs.TensorPrimitives + "\n\n" + code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenUnaryAndConversionShapesDoNotMatch()
    {
        return VerifyAsync(UnaryMismatchSource);
    }
}
