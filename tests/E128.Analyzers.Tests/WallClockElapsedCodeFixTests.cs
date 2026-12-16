using System.Threading.Tasks;
using E128.Analyzers.Style;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class WallClockElapsedCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<WallClockElapsedAnalyzer, WallClockElapsedCodeFixProvider>(
            source,
            fixedCode,
            options: CodeFixTestRunner.StrictWarnings);
    }

    private static Task VerifyFixAllAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<WallClockElapsedAnalyzer, WallClockElapsedCodeFixProvider>(
            source,
            fixedCode,
            options: CodeFixTestRunner.StrictWarnings with { FixAllIterations = 1 });
    }

    private static Task VerifyNoFixAsync(string source, ReferenceAssemblies? references = null)
    {
        return CodeFixTestRunner.NoFixAsync<WallClockElapsedAnalyzer, WallClockElapsedCodeFixProvider>(
            source,
            references: references);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_ReplacesTheLocalAndTheSubtraction()
    {
        return VerifyFixAsync(
            """
            using System;
            using System.Diagnostics;
            using System.Threading.Tasks;

            class C
            {
                async Task<TimeSpan> M()
                {
                    var start = {|E128398:DateTimeOffset.UtcNow|};
                    await Task.Delay(1);
                    var d = DateTimeOffset.UtcNow - start;
                    return d;
                }
            }
            """,
            """
            using System;
            using System.Diagnostics;
            using System.Threading.Tasks;

            class C
            {
                async Task<TimeSpan> M()
                {
                    var start = Stopwatch.GetTimestamp();
                    await Task.Delay(1);
                    var d = Stopwatch.GetElapsedTime(start);
                    return d;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_KeepsVarAndChangesAnExplicitTypeToLong()
    {
        return VerifyFixAsync(
            """
            using System;
            using System.Diagnostics;

            class C
            {
                double M()
                {
                    DateTime start = {|E128398:DateTime.UtcNow|};
                    return (DateTime.UtcNow - start).TotalMilliseconds;
                }
            }
            """,
            """
            using System;
            using System.Diagnostics;

            class C
            {
                double M()
                {
                    long start = Stopwatch.GetTimestamp();
                    return (Stopwatch.GetElapsedTime(start)).TotalMilliseconds;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_ReplacesEverySubtractionAndKeepsTrivia()
    {
        return VerifyFixAsync(
            """
            using System;
            using System.Diagnostics;

            class C
            {
                TimeSpan M()
                {
                    var start = {|E128398:DateTimeOffset.Now|};
                    var first = DateTimeOffset.Now - start;
                    var second = DateTimeOffset.Now   -   start;
                    return first + second;
                }
            }
            """,
            """
            using System;
            using System.Diagnostics;

            class C
            {
                TimeSpan M()
                {
                    var start = Stopwatch.GetTimestamp();
                    var first = Stopwatch.GetElapsedTime(start);
                    var second = Stopwatch.GetElapsedTime(start);
                    return first + second;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_QualifiesStopwatchWhenTheNamespaceIsNotImported()
    {
        return VerifyFixAsync(
            """
            using System;

            class C
            {
                TimeSpan M()
                {
                    var start = {|E128398:DateTimeOffset.UtcNow|};
                    return DateTimeOffset.UtcNow - start;
                }
            }
            """,
            """
            using System;

            class C
            {
                TimeSpan M()
                {
                    var start = global::System.Diagnostics.Stopwatch.GetTimestamp();
                    return global::System.Diagnostics.Stopwatch.GetElapsedTime(start);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_QualifiesStopwatchWhenAProjectTypeHidesTheName()
    {
        return VerifyFixAsync(
            """
            using System;
            using System.Diagnostics;

            class C
            {
                class Stopwatch
                {
                }

                TimeSpan M()
                {
                    var start = {|E128398:DateTimeOffset.UtcNow|};
                    return DateTimeOffset.UtcNow - start;
                }
            }
            """,
            """
            using System;
            using System.Diagnostics;

            class C
            {
                class Stopwatch
                {
                }

                TimeSpan M()
                {
                    var start = global::System.Diagnostics.Stopwatch.GetTimestamp();
                    return global::System.Diagnostics.Stopwatch.GetElapsedTime(start);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_WorksThroughAnAliasAndAFullyQualifiedRead()
    {
        return VerifyFixAsync(
            """
            using System.Diagnostics;
            using Clock = System.DateTimeOffset;

            class C
            {
                System.TimeSpan M()
                {
                    var start = {|E128398:System.DateTimeOffset.UtcNow|};
                    return Clock.UtcNow - start;
                }
            }
            """,
            """
            using System.Diagnostics;
            using Clock = System.DateTimeOffset;

            class C
            {
                System.TimeSpan M()
                {
                    var start = Stopwatch.GetTimestamp();
                    return Stopwatch.GetElapsedTime(start);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FixAll_FixesSeveralLocalsAcrossMethods()
    {
        return VerifyFixAllAsync(
            """
            using System;
            using System.Diagnostics;

            class C
            {
                TimeSpan M()
                {
                    var a = {|E128398:DateTimeOffset.UtcNow|};
                    var b = {|E128398:DateTime.UtcNow|};
                    var first = DateTimeOffset.UtcNow - a;
                    var second = DateTime.UtcNow - b;
                    var third = DateTimeOffset.UtcNow - a;
                    return first + second + third;
                }

                TimeSpan N()
                {
                    var start = {|E128398:DateTime.Now|};
                    return DateTime.Now - start;
                }
            }
            """,
            """
            using System;
            using System.Diagnostics;

            class C
            {
                TimeSpan M()
                {
                    var a = Stopwatch.GetTimestamp();
                    var b = Stopwatch.GetTimestamp();
                    var first = Stopwatch.GetElapsedTime(a);
                    var second = Stopwatch.GetElapsedTime(b);
                    var third = Stopwatch.GetElapsedTime(a);
                    return first + second + third;
                }

                TimeSpan N()
                {
                    var start = Stopwatch.GetTimestamp();
                    return Stopwatch.GetElapsedTime(start);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_DeclinesAMultiVariableDeclaration()
    {
        return VerifyNoFixAsync(
            """
            using System;

            class C
            {
                TimeSpan M()
                {
                    DateTimeOffset a = {|E128398:DateTimeOffset.UtcNow|}, b = DateTimeOffset.MinValue;
                    return (DateTimeOffset.UtcNow - a) + (b - b);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_DeclinesAForHeaderDeclaration()
    {
        return VerifyNoFixAsync(
            """
            using System;

            class C
            {
                TimeSpan M()
                {
                    var total = TimeSpan.Zero;
                    for (var start = {|E128398:DateTimeOffset.UtcNow|}; total < TimeSpan.FromSeconds(1); total = DateTimeOffset.UtcNow - start)
                    {
                    }

                    return total;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_DeclinesWhenGetElapsedTimeIsMissing()
    {
        return VerifyNoFixAsync(
            """
            using System;

            class C
            {
                TimeSpan M()
                {
                    var start = {|E128398:DateTimeOffset.UtcNow|};
                    return DateTimeOffset.UtcNow - start;
                }
            }
            """,
            ReferenceAssemblies.NetStandard.NetStandard20);
    }
}
