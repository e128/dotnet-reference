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

    private const string DivideSource =
        """
        class C
        {
            void Divide(float[] a, float[] b, float[] destination)
            {
                {|E128255:for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = a[i] / b[i];
                }|}
            }
        }
        """;

    private const string DivideFixed =
        """
        class C
        {
            void Divide(float[] a, float[] b, float[] destination)
            {
                TensorPrimitives.Divide(a, b.AsSpan(0, a.Length), destination);
            }
        }
        """;

    private const string RemainderSource =
        """
        class C
        {
            void Remainder(float[] a, float[] b, float[] destination)
            {
                {|E128255:for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = a[i] % b[i];
                }|}
            }
        }
        """;

    private const string RemainderFixed =
        """
        class C
        {
            void Remainder(float[] a, float[] b, float[] destination)
            {
                TensorPrimitives.Remainder(a, b.AsSpan(0, a.Length), destination);
            }
        }
        """;

    private const string IncrementSource =
        """
        class C
        {
            void Increment(float[] a, float[] destination)
            {
                {|E128255:for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = a[i] + 1f;
                }|}
            }
        }
        """;

    private const string IncrementFixed =
        """
        class C
        {
            void Increment(float[] a, float[] destination)
            {
                TensorPrimitives.Increment(a, destination);
            }
        }
        """;

    private const string DecrementSource =
        """
        class C
        {
            void Decrement(float[] a, float[] destination)
            {
                {|E128255:for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = a[i] - 1f;
                }|}
            }
        }
        """;

    private const string DecrementFixed =
        """
        class C
        {
            void Decrement(float[] a, float[] destination)
            {
                TensorPrimitives.Decrement(a, destination);
            }
        }
        """;

    private const string ClampSource =
        """
        class C
        {
            void Clamp(float[] a, float[] destination, float min, float max)
            {
                {|E128255:for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = Math.Clamp(a[i], min, max);
                }|}
            }
        }
        """;

    private const string ClampFixed =
        """
        class C
        {
            void Clamp(float[] a, float[] destination, float min, float max)
            {
                TensorPrimitives.Clamp(a, min, max, destination);
            }
        }
        """;

    private const string LeadingZeroSource =
        """
        class C
        {
            void LeadingZero(uint[] a, uint[] destination)
            {
                {|E128255:for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = (uint)System.Numerics.BitOperations.LeadingZeroCount(a[i]);
                }|}
            }
        }
        """;

    private const string LeadingZeroFixed =
        """
        class C
        {
            void LeadingZero(uint[] a, uint[] destination)
            {
                TensorPrimitives.LeadingZeroCount(a, destination);
            }
        }
        """;

    private const string ConvertSource =
        """
        class C
        {
            void Convert(int[] destination, float[] a)
            {
                {|E128255:for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = (int)a[i];
                }|}
            }
        }
        """;

    private const string ConvertFixed =
        """
        class C
        {
            void Convert(int[] destination, float[] a)
            {
                TensorPrimitives.ConvertTruncating(a, destination);
            }
        }
        """;

    private const string IsNaNSource =
        """
        class C
        {
            void IsNaN(float[] a, bool[] destination)
            {
                {|E128255:for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = float.IsNaN(a[i]);
                }|}
            }
        }
        """;

    private const string IsNaNFixed =
        """
        class C
        {
            void IsNaN(float[] a, bool[] destination)
            {
                TensorPrimitives.IsNaN(a, destination);
            }
        }
        """;

    private const string IsPow2Source =
        """
        class C
        {
            void IsPow2(int[] a, bool[] destination)
            {
                {|E128255:for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = System.Numerics.BitOperations.IsPow2(a[i]);
                }|}
            }
        }
        """;

    private const string IsPow2Fixed =
        """
        class C
        {
            void IsPow2(int[] a, bool[] destination)
            {
                TensorPrimitives.IsPow2(a, destination);
            }
        }
        """;

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_KeepsOperandOrder_WhenRightOperandDrivesTheDivideBound()
    {
        return VerifyFixAsync(
            """
            class C
            {
                void Divide(float[] a, float[] b, float[] destination)
                {
                    {|E128255:for (var i = 0; i < b.Length; i++)
                    {
                        destination[i] = a[i] / b[i];
                    }|}
                }
            }
            """,
            """
            class C
            {
                void Divide(float[] a, float[] b, float[] destination)
                {
                    TensorPrimitives.Divide(a.AsSpan(0, b.Length), b, destination);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_KeepsOperandOrder_WhenRightOperandDrivesTheRemainderBound()
    {
        return VerifyFixAsync(
            """
            class C
            {
                void Remainder(float[] a, float[] b, float[] destination)
                {
                    {|E128255:for (var i = 0; i < b.Length; i++)
                    {
                        destination[i] = a[i] % b[i];
                    }|}
                }
            }
            """,
            """
            class C
            {
                void Remainder(float[] a, float[] b, float[] destination)
                {
                    TensorPrimitives.Remainder(a.AsSpan(0, b.Length), b, destination);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ManualSpanElementwiseCodeFix_RewritesWidenedPrimitives_WhenMatched()
    {
        await VerifyFixAsync(DivideSource, DivideFixed);
        await VerifyFixAsync(RemainderSource, RemainderFixed);
        await VerifyFixAsync(IncrementSource, IncrementFixed);
        await VerifyFixAsync(DecrementSource, DecrementFixed);
        await VerifyFixAsync(ClampSource, ClampFixed);
        await VerifyFixAsync(LeadingZeroSource, LeadingZeroFixed);
        await VerifyFixAsync(ConvertSource, ConvertFixed);
        await VerifyFixAsync(IsNaNSource, IsNaNFixed);
        await VerifyFixAsync(IsPow2Source, IsPow2Fixed);
    }
}
