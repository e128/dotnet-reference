using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ManualSpanElementwiseUnaryMathBranchTests
{
    private const string RoundlessTensorPrimitives =
        """
        namespace System.Numerics.Tensors
        {
            public static class TensorPrimitives
            {
                public static void Add(ReadOnlySpan<float> x, ReadOnlySpan<float> y, Span<float> destination)
                {
                }
            }
        }
        """;

    private const string TwoTypeParameterTensorPrimitives =
        """
        namespace System.Numerics.Tensors
        {
            public static class TensorPrimitives
            {
                public static void Add<TLeft, TRight>(
                    ReadOnlySpan<TLeft> x,
                    ReadOnlySpan<TLeft> y,
                    Span<TLeft> destination)
                {
                }
            }
        }
        """;

    private const string UnaryMathMismatchSource =
        """
        class C
        {
            void LogWithBase(double[] a, double[] destination)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = Math.Log(a[i], 2.0);
                }
            }

            void SineOfLiteral(double[] destination)
            {
                for (var i = 0; i < destination.Length; i++)
                {
                    destination[i] = Math.Sin(1.0);
                }
            }

            void AbsOfIntegers(int[] a, int[] destination)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = Math.Abs(a[i]);
                }
            }

            void CosineNotDeclared(double[] a, double[] destination)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = Math.Cos(a[i]);
                }
            }

            void RoundOfLiteral(double[] destination)
            {
                for (var i = 0; i < destination.Length; i++)
                {
                    destination[i] = Math.Round(1.5);
                }
            }

            void RoundOfDecimals(decimal[] a, decimal[] destination)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = Math.Round(a[i]);
                }
            }
        }
        """;

    private const string RoundlessSource =
        """
        class C
        {
            void RoundSingle(float[] a, float[] destination)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = MathF.Round(a[i]);
                }
            }

            void RoundDigits(double[] a, double[] destination)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = Math.Round(a[i], 2);
                }
            }
        }
        """;

    private const string InvocationMismatchSource =
        """
        class C
        {
            static class Helper
            {
                public static float Round(float value) => value;
            }

            void RoundFromAnotherType(float[] a, float[] destination)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = Helper.Round(a[i]);
                }
            }

            void ClampIntegers(int[] a, int[] destination)
            {
                for (var i = 0; i < a.Length; i++)
                {
                    destination[i] = Math.Clamp(a[i], 0, 10);
                }
            }
        }
        """;

    private static Task VerifyAsync(string code, string tensorStub = TestStubs.TensorPrimitives)
    {
        return AnalyzerTestRunner.VerifyAsync<ManualSpanElementwiseAnalyzer>(
            "using System;\n\n" + tensorStub + "\n\n" + code);
    }

    private static Task VerifyIgnoringCompilerErrorsAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<ManualSpanElementwiseAnalyzer>(
            "using System;\n\n" + TestStubs.TensorPrimitives + "\n\n" + code,
            options: new AnalyzerTestOptions { CompilerDiagnostics = CompilerDiagnostics.None });
    }

    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        const string roundStub = """
                                 namespace System.Numerics.Tensors
                                 {
                                     internal static class TensorPrimitives
                                     {
                                         public static void Round(ReadOnlySpan<double> x, int digits, MidpointRounding mode, Span<double> destination)
                                         {
                                         }
                                     }
                                 }
                                 """;
        return CodeFixTestRunner.RunAsync<ManualSpanElementwiseAnalyzer, ManualSpanElementwiseCodeFixProvider>(
            "using System;\n\n" + roundStub + "\n\n" + source,
            "using System;\nusing System.Numerics.Tensors;\n\n" + roundStub + "\n\n" + fixedCode,
            options: CodeFixTestRunner.StrictWarnings);
    }

    private static Task VerifyNoFixAsync(string source)
    {
        return CodeFixTestRunner.NoFixAsync<ManualSpanElementwiseAnalyzer, ManualSpanElementwiseCodeFixProvider>(
            "using System;\n\n" + TestStubs.TensorPrimitives + "\n\n" + source);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenUnaryMathAndRoundArgumentsDoNotQualify()
    {
        return VerifyAsync(UnaryMathMismatchSource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenUnaryMathReturnTypeDiffersFromTheElement()
    {
        return VerifyIgnoringCompilerErrorsAsync("""
                                                 class C
                                                 {
                                                     void SquareRoot(float[] a, float[] destination)
                                                     {
                                                         for (var i = 0; i < a.Length; i++)
                                                         {
                                                             destination[i] = Math.Sqrt(a[i]);
                                                         }
                                                     }
                                                 }
                                                 """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRoundSpecifiesModeWithoutDigits()
    {
        return VerifyAsync(
            """
            class C
            {
                void Round(double[] source, double[] destination)
                {
                    for (var i = 0; i < source.Length; i++)
                    {
                        destination[i] = Math.Round(source[i], MidpointRounding.AwayFromZero);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTensorPrimitivesDeclaresNoRound()
    {
        return VerifyAsync(RoundlessSource, RoundlessTensorPrimitives);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnInvocationTargetsAnotherTypeOrANonFloatingElement()
    {
        return VerifyAsync(InvocationMismatchSource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheInvocationDoesNotBindToAMethod()
    {
        return VerifyIgnoringCompilerErrorsAsync("""
                                                 class C
                                                 {
                                                     void Unbound(float[] a, float[] destination)
                                                     {
                                                         for (var i = 0; i < a.Length; i++)
                                                         {
                                                             destination[i] = Missing(a[i]);
                                                         }
                                                     }
                                                 }
                                                 """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheOnlyDeclaredOverloadHasTwoTypeParameters()
    {
        return VerifyAsync(
            """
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
            """,
            TwoTypeParameterTensorPrimitives);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_ReplacesRoundLoopWithExplicitMidpointMode()
    {
        return VerifyFixAsync(
            """
            class C
            {
                void M(double[] source, double[] destination)
                {
                    {|E128255:for (var i = 0; i < source.Length; i++)
                    {
                        destination[i] = Math.Round(source[i], 2, MidpointRounding.AwayFromZero);
                    }|}
                }
            }
            """,
            """
            class C
            {
                void M(double[] source, double[] destination)
                {
                    TensorPrimitives.Round(source, 2, MidpointRounding.AwayFromZero, destination);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenADestinationArrayReceivesASpanSource()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                void Add(float[] a, ReadOnlySpan<float> b, float[] destination)
                {
                    {|E128255:for (var i = 0; i < a.Length; i++)
                    {
                        destination[i] = a[i] + b[i];
                    }|}
                }
            }
            """);
    }
}
