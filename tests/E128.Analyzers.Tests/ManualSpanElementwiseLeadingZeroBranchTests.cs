using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ManualSpanElementwiseLeadingZeroBranchTests
{
    private const string LeadingZeroMismatchSource =
        """
        class C
        {
            sealed class FloatList
            {
                public int Length => 0;

                public float this[int index] => 0f;
            }

            sealed class InstanceHelper
            {
                public uint LeadingZeroCount(float value) => 0;
            }

            void CastUintInput(uint[] values, uint[] destination)
            {
                for (var i = 0; i < values.Length; i++)
                {
                    destination[i] = (uint)System.Numerics.BitOperations.LeadingZeroCount((uint)values[i]);
                }
            }

            void LongCastInput(long[] values, long[] destination)
            {
                for (var i = 0; i < values.Length; i++)
                {
                    destination[i] = (long)System.Numerics.BitOperations.LeadingZeroCount((ulong)values[i]);
                }
            }

            void IntCastInput(int[] values, int[] destination)
            {
                for (var i = 0; i < values.Length; i++)
                {
                    destination[i] = System.Numerics.BitOperations.LeadingZeroCount((uint)values[i]);
                }
            }

            void IntCastToUlong(int[] values, int[] destination)
            {
                for (var i = 0; i < values.Length; i++)
                {
                    destination[i] = System.Numerics.BitOperations.LeadingZeroCount((ulong)values[i]);
                }
            }

            void LongCastToUint(long[] values, long[] destination)
            {
                for (var i = 0; i < values.Length; i++)
                {
                    destination[i] = System.Numerics.BitOperations.LeadingZeroCount((uint)values[i]);
                }
            }

            void UlongInput(ulong[] values, ulong[] destination)
            {
                for (var i = 0; i < values.Length; i++)
                {
                    destination[i] = (ulong)System.Numerics.BitOperations.LeadingZeroCount(values[i]);
                }
            }

            void DoubleInput(double[] values, double[] destination)
            {
                for (var i = 0; i < values.Length; i++)
                {
                    destination[i] = System.Numerics.BitOperations.LeadingZeroCount((uint)values[i]);
                }
            }

            void LiteralInput(uint[] destination)
            {
                for (var i = 0; i < destination.Length; i++)
                {
                    destination[i] = (uint)System.Numerics.BitOperations.LeadingZeroCount((uint)1);
                }
            }

            void ListInput(uint[] destination, FloatList values)
            {
                for (var i = 0; i < values.Length; i++)
                {
                    destination[i] = (uint)System.Numerics.BitOperations.LeadingZeroCount((uint)values[i]);
                }
            }

            void ReceiverMismatch(uint[] values, int[] destination)
            {
                for (var i = 0; i < values.Length; i++)
                {
                    destination[i] = (int)System.Numerics.BitOperations.LeadingZeroCount((uint)values[i]);
                }
            }

            void OuterCastMismatch(uint[] values, long[] destination)
            {
                for (var i = 0; i < values.Length; i++)
                {
                    destination[i] = (uint)System.Numerics.BitOperations.LeadingZeroCount(values[i]);
                }
            }

            void InstanceHelperCast(uint[] destination, float[] values, InstanceHelper helper)
            {
                for (var i = 0; i < values.Length; i++)
                {
                    destination[i] = (uint)helper.LeadingZeroCount(values[i]);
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
    public Task Silent_WhenLeadingZeroInputsDoNotMatch()
    {
        return VerifyAsync(LeadingZeroMismatchSource);
    }
}
