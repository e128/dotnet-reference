using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class InlineInterpolatedThrowAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAggressiveInliningMethodBuildsInterpolatedThrow()
    {
        return AnalyzerTestRunner.VerifyAsync<InlineInterpolatedThrowAnalyzer>("""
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
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenValueReturningMethodHasEarlierReturn()
    {
        return AnalyzerTestRunner.VerifyAsync<InlineInterpolatedThrowAnalyzer>("""
            using System;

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
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMethodHasNoHotPathSignal()
    {
        return AnalyzerTestRunner.VerifyAsync<InlineInterpolatedThrowAnalyzer>("""
            using System;

            class C
            {
                void M(int value)
                {
                    throw new InvalidCastException($"Bad value {int.MaxValue}");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenThrowMessageIsNotInterpolated()
    {
        return AnalyzerTestRunner.VerifyAsync<InlineInterpolatedThrowAnalyzer>("""
            using System;

            class C
            {
                int M(int value)
                {
                    if (value > 0)
                    {
                        return value;
                    }

                    throw new InvalidCastException("Bad value");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenThrowSitsInCatchClause()
    {
        return AnalyzerTestRunner.VerifyAsync<InlineInterpolatedThrowAnalyzer>("""
            using System;

            class C
            {
                int M(int value)
                {
                    if (value > 0)
                    {
                        return value;
                    }

                    try
                    {
                        return int.Parse("x");
                    }
                    catch (FormatException)
                    {
                        throw new InvalidCastException($"Bad value {int.MaxValue}");
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTargetFrameworkLacksDoesNotReturn()
    {
        return AnalyzerTestRunner.VerifyAsync<InlineInterpolatedThrowAnalyzer>(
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
                        throw new InvalidCastException($"Bad value {int.MaxValue}");
                    }
                }
            }
            """,
            options: new AnalyzerTestOptions { References = ReferenceAssemblies.NetStandard.NetStandard20 });
    }
}
