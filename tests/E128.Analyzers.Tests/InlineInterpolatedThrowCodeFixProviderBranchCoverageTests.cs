using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class InlineInterpolatedThrowCodeFixProviderBranchCoverageTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<InlineInterpolatedThrowAnalyzer, InlineInterpolatedThrowCodeFixProvider>(
            source,
            fixedCode,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_VoidMethodUsesVoidHelper()
    {
        return VerifyFixAsync(
            """
            using System;
            using System.Runtime.CompilerServices;

            class C
            {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                void M(int value)
                {
                    if (value < 0)
                    {
                        {|E128401:throw new InvalidCastException($"Bad value {int.MaxValue}");|}
                    }
                }
            }
            """,
            """
            using System;
            using System.Runtime.CompilerServices;

            class C
            {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                void M(int value)
                {
                    if (value < 0)
                    {
                        ThrowInvalidCastException();
                    }
                }

                [System.Diagnostics.CodeAnalysis.DoesNotReturn]
                private static void ThrowInvalidCastException()
                {
                    throw new InvalidCastException($"Bad value {int.MaxValue}");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_UsesNumberedHelperNameWhenBaseNameExists()
    {
        return VerifyFixAsync(
            """
            using System;
            using System.Runtime.CompilerServices;

            class C
            {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                int M(int value)
                {
                    if (value > 0)
                    {
                        return value;
                    }

                    {|E128401:throw new InvalidCastException($"Bad value {int.MaxValue}");|}
                }

                private static void ThrowInvalidCastException()
                {
                }
            }
            """,
            """
            using System;
            using System.Runtime.CompilerServices;

            class C
            {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                int M(int value)
                {
                    if (value > 0)
                    {
                        return value;
                    }

                    return ThrowInvalidCastException2();
                }

                private static void ThrowInvalidCastException()
                {
                }

                [System.Diagnostics.CodeAnalysis.DoesNotReturn]
                private static int ThrowInvalidCastException2()
                {
                    throw new InvalidCastException($"Bad value {int.MaxValue}");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTypeIsInterface()
    {
        return CodeFixTestRunner.NoFixAsync<InlineInterpolatedThrowAnalyzer, InlineInterpolatedThrowCodeFixProvider>("""
            using System;
            using System.Runtime.CompilerServices;

            interface I
            {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                int M(int value)
                {
                    if (value > 0)
                    {
                        return value;
                    }

                    {|E128401:throw new InvalidCastException($"Bad value {int.MaxValue}");|}
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenMethodIsAsync()
    {
        return CodeFixTestRunner.NoFixAsync<InlineInterpolatedThrowAnalyzer, InlineInterpolatedThrowCodeFixProvider>("""
            using System;
            using System.Threading.Tasks;

            class C
            {
                async Task<int> M(int value)
                {
                    await Task.Yield();
                    if (value > 0)
                    {
                        return value;
                    }

                    {|E128401:throw new InvalidCastException($"Bad value {int.MaxValue}");|}
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenMethodReturnsByReference()
    {
        return CodeFixTestRunner.NoFixAsync<InlineInterpolatedThrowAnalyzer, InlineInterpolatedThrowCodeFixProvider>("""
            using System;

            class C
            {
                private int field;

                ref int M(ref int value)
                {
                    if (value > 0)
                    {
                        return ref value;
                    }

                    {|E128401:throw new InvalidCastException($"Bad value {int.MaxValue}");|}
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenMessageReferencesTypeParameter()
    {
        return CodeFixTestRunner.NoFixAsync<InlineInterpolatedThrowAnalyzer, InlineInterpolatedThrowCodeFixProvider>("""
            using System;

            class C
            {
                int M<T>(T value)
                {
                    if (value is not null)
                    {
                        return 1;
                    }

                    {|E128401:throw new InvalidCastException($"Bad value {typeof(T)}");|}
                }
            }
            """);
    }
}
