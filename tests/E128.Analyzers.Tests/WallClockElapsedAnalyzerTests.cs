using System.Threading.Tasks;
using E128.Analyzers.Style;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class WallClockElapsedAnalyzerTests
{
    private static Task VerifyAsync(string code, params DiagnosticResult[] expected)
    {
        return AnalyzerTestRunner.VerifyAsync<WallClockElapsedAnalyzer>(code, expected);
    }

    private static DiagnosticResult Diag(int markupKey, params int[] subtractionKeys)
    {
        var result = new DiagnosticResult("E128398", DiagnosticSeverity.Warning).WithLocation(markupKey);
        foreach (var key in subtractionKeys)
        {
            result = result.WithLocation(key);
        }

        return result;
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAwaitedDateTimeOffsetUtcNowIsSubtracted()
    {
        return VerifyAsync(
            """
            using System;
            using System.Threading.Tasks;

            class C
            {
                async Task<TimeSpan> M()
                {
                    var start = {|#0:DateTimeOffset.UtcNow|};
                    await Task.Delay(1);
                    var d = {|#1:DateTimeOffset.UtcNow - start|};
                    return d;
                }
            }
            """,
            Diag(0, 1));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_DateTimeUtcNow()
    {
        return VerifyAsync(
            """
            using System;

            class C
            {
                TimeSpan M()
                {
                    var start = {|#0:DateTime.UtcNow|};
                    return {|#1:DateTime.UtcNow - start|};
                }
            }
            """,
            Diag(0, 1));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_DateTimeOffsetNow()
    {
        return VerifyAsync(
            """
            using System;

            class C
            {
                TimeSpan M()
                {
                    var start = {|#0:DateTimeOffset.Now|};
                    return {|#1:DateTimeOffset.Now - start|};
                }
            }
            """,
            Diag(0, 1));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ExplicitlyTypedLocal()
    {
        return VerifyAsync(
            """
            using System;

            class C
            {
                double M()
                {
                    DateTimeOffset start = {|#0:DateTimeOffset.UtcNow|};
                    return ({|#1:DateTimeOffset.UtcNow - start|}).TotalMilliseconds;
                }
            }
            """,
            Diag(0, 1));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_FullyQualifiedAndAliasedReference()
    {
        return VerifyAsync(
            """
            using Clock = System.DateTimeOffset;

            class C
            {
                System.TimeSpan M()
                {
                    var start = {|#0:System.DateTimeOffset.UtcNow|};
                    return {|#1:Clock.UtcNow - start|};
                }
            }
            """,
            Diag(0, 1));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_OnceForSeveralSubtractions()
    {
        return VerifyAsync(
            """
            using System;

            class C
            {
                TimeSpan M()
                {
                    var start = {|#0:DateTimeOffset.UtcNow|};
                    var first = {|#1:DateTimeOffset.UtcNow - start|};
                    var second = {|#2:DateTimeOffset.UtcNow - start|};
                    return first + second;
                }
            }
            """,
            Diag(0, 1, 2));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_TwoIndependentLocals()
    {
        return VerifyAsync(
            """
            using System;

            class C
            {
                TimeSpan M()
                {
                    var a = {|#0:DateTimeOffset.UtcNow|};
                    var b = {|#1:DateTime.UtcNow|};
                    return ({|#2:DateTimeOffset.UtcNow - a|}) + ({|#3:DateTime.UtcNow - b|});
                }
            }
            """,
            Diag(0, 2),
            Diag(1, 3));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_InsideALoop()
    {
        return VerifyAsync(
            """
            using System;

            class C
            {
                void M(int count)
                {
                    for (var i = 0; i < count; i++)
                    {
                        var start = {|#0:DateTimeOffset.UtcNow|};
                        Console.WriteLine({|#1:DateTimeOffset.UtcNow - start|});
                    }
                }
            }
            """,
            Diag(0, 1));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_InsideALambdaThatOwnsBothReads()
    {
        return VerifyAsync(
            """
            using System;

            class C
            {
                readonly Func<TimeSpan> _work = () =>
                {
                    var start = {|#0:DateTimeOffset.UtcNow|};
                    return {|#1:DateTimeOffset.UtcNow - start|};
                };

                TimeSpan Run() => _work();
            }
            """,
            Diag(0, 1));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_InAPropertyAccessor()
    {
        return VerifyAsync(
            """
            using System;

            class C
            {
                TimeSpan Elapsed
                {
                    get
                    {
                        var start = {|#0:DateTimeOffset.UtcNow|};
                        return {|#1:DateTimeOffset.UtcNow - start|};
                    }
                }
            }
            """,
            Diag(0, 1));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_DateTimeNowThroughAnAlias()
    {
        return VerifyAsync(
            """
            using System;
            using Clock = System.DateTime;

            class C
            {
                TimeSpan M()
                {
                    var start = {|#0:Clock.Now|};
                    return {|#1:DateTime.Now - start|};
                }
            }
            """,
            Diag(0, 1));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_InAPartialTypeDeclaration()
    {
        return VerifyAsync(
            """
            using System;

            partial class C
            {
                public partial TimeSpan M();
            }

            partial class C
            {
                public partial TimeSpan M()
                {
                    var start = {|#0:DateTimeOffset.UtcNow|};
                    return {|#1:DateTimeOffset.UtcNow - start|};
                }
            }
            """,
            Diag(0, 1));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenStopwatchGetElapsedTimeIsMissing()
    {
        return AnalyzerTestRunner.VerifyAsync<WallClockElapsedAnalyzer>(
            """
            using System;

            class C
            {
                TimeSpan M()
                {
                    var start = {|#0:DateTimeOffset.UtcNow|};
                    return {|#1:DateTimeOffset.UtcNow - start|};
                }
            }
            """,
            [Diag(0, 1)],
            new AnalyzerTestOptions { References = ReferenceAssemblies.NetStandard.NetStandard20 });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_OnAStoredTimestamp()
    {
        return VerifyAsync(
            """
            using System;

            class Record
            {
                public DateTimeOffset CreatedAt { get; set; }
            }

            class C
            {
                TimeSpan Age(Record record) => DateTimeOffset.UtcNow - record.CreatedAt;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalIsReturned()
    {
        return VerifyAsync(
            """
            using System;

            class C
            {
                DateTimeOffset M(out TimeSpan elapsed)
                {
                    var start = DateTimeOffset.UtcNow;
                    elapsed = DateTimeOffset.UtcNow - start;
                    return start;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalIsPassedOrLogged()
    {
        return VerifyAsync(
            """
            using System;

            class C
            {
                TimeSpan M()
                {
                    var start = DateTimeOffset.UtcNow;
                    Console.WriteLine(start);
                    return DateTimeOffset.UtcNow - start;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalIsStoredInAField()
    {
        return VerifyAsync(
            """
            using System;

            class C
            {
                private DateTimeOffset _startedAt;

                TimeSpan M()
                {
                    var start = DateTimeOffset.UtcNow;
                    _startedAt = start;
                    return DateTimeOffset.UtcNow - start;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalIsInterpolated()
    {
        return VerifyAsync(
            """
            using System;

            class C
            {
                string M()
                {
                    var start = DateTimeOffset.UtcNow;
                    var elapsed = DateTimeOffset.UtcNow - start;
                    return $"{start:o} {elapsed}";
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalIsAssignedAgain()
    {
        return VerifyAsync(
            """
            using System;

            class C
            {
                TimeSpan M()
                {
                    var start = DateTimeOffset.UtcNow;
                    var first = DateTimeOffset.UtcNow - start;
                    start = DateTimeOffset.UtcNow;
                    return first + (DateTimeOffset.UtcNow - start);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalIsTheMinuend()
    {
        return VerifyAsync(
            """
            using System;

            class C
            {
                TimeSpan M(DateTimeOffset deadline)
                {
                    var start = DateTimeOffset.UtcNow;
                    return deadline - start;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_OnAStopwatch()
    {
        return VerifyAsync(
            """
            using System;
            using System.Diagnostics;

            class C
            {
                TimeSpan M()
                {
                    var start = Stopwatch.GetTimestamp();
                    return Stopwatch.GetElapsedTime(start);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_OnAProjectTypeNamedDateTimeOffset()
    {
        return VerifyAsync(
            """
            using System;

            namespace Mine
            {
                struct DateTimeOffset
                {
                    public static DateTimeOffset UtcNow => default;

                    public static TimeSpan operator -(DateTimeOffset left, DateTimeOffset right) => TimeSpan.Zero;
                }

                class C
                {
                    TimeSpan M()
                    {
                        var start = DateTimeOffset.UtcNow;
                        return DateTimeOffset.UtcNow - start;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_OnAProjectTypeNamedDateTime()
    {
        return VerifyAsync(
            """
            using System;

            namespace Mine
            {
                struct DateTime
                {
                    public static DateTime Now => default;

                    public static TimeSpan operator -(DateTime left, DateTime right) => TimeSpan.Zero;
                }

                class C
                {
                    TimeSpan M()
                    {
                        var start = DateTime.Now;
                        return DateTime.Now - start;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheClocksDiffer()
    {
        return VerifyAsync(
            """
            using System;

            class C
            {
                TimeSpan M()
                {
                    var start = DateTimeOffset.Now;
                    return DateTimeOffset.UtcNow - start;
                }

                TimeSpan MixedDateTime()
                {
                    var start = DateTime.Now;
                    return DateTime.UtcNow - start;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLeftOperandIsConverted()
    {
        return VerifyAsync(
            """
            using System;

            class C
            {
                TimeSpan M()
                {
                    var start = DateTimeOffset.UtcNow;
                    return DateTime.UtcNow - start;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenALambdaCapturesTheLocal()
    {
        return VerifyAsync(
            """
            using System;

            class C
            {
                Func<TimeSpan> M()
                {
                    var start = DateTimeOffset.UtcNow;
                    return () => DateTimeOffset.UtcNow - start;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenALocalFunctionCapturesTheLocal()
    {
        return VerifyAsync(
            """
            using System;

            class C
            {
                TimeSpan M()
                {
                    var start = DateTimeOffset.UtcNow;
                    return Elapsed();

                    TimeSpan Elapsed() => DateTimeOffset.UtcNow - start;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalNeverFeedsASubtraction()
    {
        return VerifyAsync(
            """
            using System;

            class C
            {
                bool M()
                {
                    var start = DateTimeOffset.UtcNow;
                    return start.Year > 2000;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_OnANullableLocal()
    {
        return VerifyAsync(
            """
            using System;

            class C
            {
                TimeSpan? M()
                {
                    DateTimeOffset? start = DateTimeOffset.UtcNow;
                    return DateTimeOffset.UtcNow - start;
                }

                TimeSpan? LiftedDateTime()
                {
                    DateTime? start = DateTime.Now;
                    return DateTime.Now - start;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_OnTheSubtractMethodForm()
    {
        return VerifyAsync(
            """
            using System;

            class C
            {
                TimeSpan M()
                {
                    var start = DateTimeOffset.UtcNow;
                    return DateTimeOffset.UtcNow.Subtract(start);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalIsNamedInNameof()
    {
        return VerifyAsync(
            """
            using System;

            class C
            {
                string M()
                {
                    var start = DateTimeOffset.UtcNow;
                    var elapsed = DateTimeOffset.UtcNow - start;
                    return nameof(start) + elapsed;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_OnNameofUtcNow()
    {
        return VerifyAsync(
            """
            using System;

            class C
            {
                string M() => nameof(DateTimeOffset.UtcNow);
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_InGeneratedCode()
    {
        return VerifyAsync(
            """
            // <auto-generated/>
            using System;

            class C
            {
                TimeSpan M()
                {
                    var start = DateTimeOffset.UtcNow;
                    return DateTimeOffset.UtcNow - start;
                }
            }
            """);
    }
}
