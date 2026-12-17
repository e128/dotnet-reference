using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class InlineInterpolatedThrowCodeFixTests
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
    public Task Fix_MovesThrowIntoDoesNotReturnHelper()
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

                    return ThrowInvalidCastException();
                }

                [System.Diagnostics.CodeAnalysis.DoesNotReturn]
                private static int ThrowInvalidCastException()
                {
                    throw new InvalidCastException($"Bad value {int.MaxValue}");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_UsesInstanceHelperForInstanceMemberReference()
    {
        return VerifyFixAsync(
            """
            using System;

            class C
            {
                private readonly string name = "x";

                int M(int value)
                {
                    if (value > 0)
                    {
                        return value;
                    }

                    {|E128401:throw new InvalidCastException($"Bad {name}");|}
                }
            }
            """,
            """
            using System;

            class C
            {
                private readonly string name = "x";

                int M(int value)
                {
                    if (value > 0)
                    {
                        return value;
                    }

                    return ThrowInvalidCastException();
                }

                [System.Diagnostics.CodeAnalysis.DoesNotReturn]
                private int ThrowInvalidCastException()
                {
                    throw new InvalidCastException($"Bad {name}");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_UsesShortAttributeNameWhenUsingExists()
    {
        return VerifyFixAsync(
            """
            using System;
            using System.Diagnostics.CodeAnalysis;

            class C
            {
                int M(int value)
                {
                    if (value > 0)
                    {
                        return value;
                    }

                    {|E128401:throw new InvalidCastException($"Bad value {int.MaxValue}");|}
                }
            }
            """,
            """
            using System;
            using System.Diagnostics.CodeAnalysis;

            class C
            {
                int M(int value)
                {
                    if (value > 0)
                    {
                        return value;
                    }

                    return ThrowInvalidCastException();
                }

                [DoesNotReturn]
                private static int ThrowInvalidCastException()
                {
                    throw new InvalidCastException($"Bad value {int.MaxValue}");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenMessageReferencesLocal()
    {
        return CodeFixTestRunner.NoFixAsync<InlineInterpolatedThrowAnalyzer, InlineInterpolatedThrowCodeFixProvider>("""
            using System;

            class C
            {
                int M(int value)
                {
                    if (value > 0)
                    {
                        return value;
                    }

                    {|E128401:throw new InvalidCastException($"Bad {value}");|}
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenThrowIsBracelessIfBody()
    {
        return CodeFixTestRunner.NoFixAsync<InlineInterpolatedThrowAnalyzer, InlineInterpolatedThrowCodeFixProvider>("""
            using System;

            class C
            {
                int M(int value)
                {
                    if (value > 0)
                    {
                        return value;
                    }

                    if (value < 0)
                        {|E128401:throw new InvalidCastException($"Bad value {int.MaxValue}");|}

                    return 0;
                }
            }
            """);
    }
}
