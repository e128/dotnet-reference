using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class LargeStructByValueReturnAndFixBranchTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task ReturnExpressions_ReportStorageAndIgnoreFreshValues()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeStructByValueAnalyzer>("""
            using System;

            struct Pair
            {
                public long A;
                public long B;
            }

            class C
            {
                private static Pair _first;
                private static Pair _second;
                private static Pair? _optional;

                private static ref readonly Pair First => ref _first;
                private static ref readonly Pair? Optional => ref _optional;
                private static ref Pair Lookup() => ref _second;
                private static Pair Copy => _first;

                static {|E128217:Pair|} FromParameter(in Pair value) => value;

                static {|E128217:Pair|} FromSwitch(int index) => index switch
                {
                    0 => First,
                    1 => Lookup(),
                    _ => throw new InvalidOperationException(),
                };

                static {|E128217:Pair|} FromCoalesce() => Optional ?? _first;

                static Pair FromValueProperty() => Copy;

                static Pair FromMixedSwitch(int index) => index switch
                {
                    0 => _first,
                    _ => new Pair(),
                };
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ConditionalBlock_ReportsOnlyWhenEveryReturnUsesStorage()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeStructByValueAnalyzer>("""
            struct Pair
            {
                public long A;
                public long B;
            }

            class C
            {
                private static Pair _first;
                private static Pair _second;

                static {|E128217:Pair|} FromStorage(bool flag)
                {
                    if (flag)
                        return _first;
                    else
                        return _second;
                }

                static Pair FromMixedValues(bool flag)
                {
                    if (flag)
                        return _first;
                    else
                        return new Pair();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AllowsOverloadsWithDifferentArityOrTypes()
    {
        return CodeFixTestRunner.RunAsync<LargeStructByValueAnalyzer, LargeStructByValueCodeFixProvider>(
            """
            readonly struct Big
            {
                public readonly long A;
                public readonly long B;

                public Big(long value) { A = value; B = value; }
            }

            class C
            {
                static void Use({|E128217:Big value|}, int count) { }
                static void Use(in Big value) { }
                static void Use(in Big value, long count) { }
                static void Use<T>(in Big value, int count) { }
            }
            """,
            """
            readonly struct Big
            {
                public readonly long A;
                public readonly long B;

                public Big(long value) { A = value; B = value; }
            }

            class C
            {
                static void Use(in Big value, int count) { }
                static void Use(in Big value) { }
                static void Use(in Big value, long count) { }
                static void Use<T>(in Big value, int count) { }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAnArrayElementOfTheParameterIsModified()
    {
        return CodeFixTestRunner.NoFixAsync<LargeStructByValueAnalyzer, LargeStructByValueCodeFixProvider>(
            """
            readonly struct Big
            {
                public readonly int[] Items;
                public readonly long A;
                public readonly long B;

                public Big(int[] items) { Items = items; A = 0; B = 0; }
            }

            class C
            {
                static void Use({|E128217:Big value|}) => value.Items[0]++;
            }
            """,
            CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_WhenAnArrayElementOfTheParameterIsRead()
    {
        return CodeFixTestRunner.RunAsync<LargeStructByValueAnalyzer, LargeStructByValueCodeFixProvider>(
            """
            readonly struct Big
            {
                public readonly int[] Items;
                public readonly long A;
                public readonly long B;

                public Big(int[] items) { Items = items; A = 0; B = 0; }
            }

            class C
            {
                static int Use({|E128217:Big value|}) => value.Items[0];
            }
            """,
            """
            readonly struct Big
            {
                public readonly int[] Items;
                public readonly long A;
                public readonly long B;

                public Big(int[] items) { Items = items; A = 0; B = 0; }
            }

            class C
            {
                static int Use(in Big value) => value.Items[0];
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }
}
