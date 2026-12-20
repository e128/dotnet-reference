using System.Globalization;
using System.Text;
using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class InlineInterpolatedThrowCodeFixShapeTests
{
    private const string ThisMessageSource = """
        using System;

        class C
        {
            int M(int value)
            {
                if (value > 0)
                {
                    return value;
                }

                {|E128401:throw new InvalidCastException($"Bad {this}");|}
            }
        }
        """;

    private const string ThisMessageFixed = """
        using System;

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

            [System.Diagnostics.CodeAnalysis.DoesNotReturn]
            private int ThrowInvalidCastException()
            {
                throw new InvalidCastException($"Bad {this}");
            }
        }
        """;

    private const string NestedFunctionsSource = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        class C
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            int M(int value)
            {
                Func<int> f = () => value;
                int Local() { return value; }
                IEnumerable<int> Sequence()
                {
                    yield return value;
                }

                if (value > 0)
                {
                    return f() + Local();
                }

                foreach (var item in Sequence())
                {
                    return item;
                }

                {|E128401:throw new InvalidCastException($"Bad value {int.MaxValue}");|}
            }
        }
        """;

    private const string NestedFunctionsFixed = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        class C
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            int M(int value)
            {
                Func<int> f = () => value;
                int Local() { return value; }
                IEnumerable<int> Sequence()
                {
                    yield return value;
                }

                if (value > 0)
                {
                    return f() + Local();
                }

                foreach (var item in Sequence())
                {
                    return item;
                }

                return ThrowInvalidCastException();
            }

            [System.Diagnostics.CodeAnalysis.DoesNotReturn]
            private static int ThrowInvalidCastException()
            {
                throw new InvalidCastException($"Bad value {int.MaxValue}");
            }
        }
        """;

    private const string IteratorSource = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        class C
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            IEnumerable<int> M(int value)
            {
                yield return value;
                {|E128401:throw new InvalidCastException($"Bad value {int.MaxValue}");|}
            }
        }
        """;

    private const string StaticInstanceSource = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Text;

        class C
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            static int M(int value)
            {
                if (value > 0)
                {
                    return value;
                }

                {|E128401:throw new InvalidCastException($"Bad {new StringBuilder().Length}");|}
            }
        }
        """;

    private const string StaticInstanceFixed = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Text;

        class C
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            static int M(int value)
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
                throw new InvalidCastException($"Bad {new StringBuilder().Length}");
            }
        }
        """;

    private const string DirectiveSource = """
        using System;
        using System.Runtime.CompilerServices;

        class C
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            void M(int value)
            {
                if (value < 0)
                {
                    {|E128401:throw new InvalidCastException(
        #if true
                        $"Bad value {int.MaxValue}"
        #endif
                    );|}
                }
            }
        }
        """;

    private static string ExhaustedHelperNamesSource()
    {
        var builder = new StringBuilder()
            .AppendLine("using System;")
            .AppendLine("using System.Runtime.CompilerServices;")
            .AppendLine()
            .AppendLine("class C")
            .AppendLine("{")
            .AppendLine("    [MethodImpl(MethodImplOptions.AggressiveInlining)]")
            .AppendLine("    int M(int value)")
            .AppendLine("    {")
            .AppendLine("        if (value > 0)")
            .AppendLine("        {")
            .AppendLine("            return value;")
            .AppendLine("        }")
            .AppendLine()
            .AppendLine("        {|E128401:throw new InvalidCastException($\"Bad value {int.MaxValue}\");|}")
            .AppendLine("    }")
            .AppendLine()
            .AppendLine("    private static void ThrowInvalidCastException() { }");

        for (var suffix = 2; suffix <= 99; suffix++)
        {
            builder.AppendLine(
                CultureInfo.InvariantCulture,
                $"    private static void ThrowInvalidCastException{suffix}() {{ }}");
        }

        return builder.AppendLine("}").ToString();
    }

    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<InlineInterpolatedThrowAnalyzer, InlineInterpolatedThrowCodeFixProvider>(
            source,
            fixedCode,
            options: CodeFixTestRunner.StrictWarnings);
    }

    private static Task VerifyNoFixAsync(string source)
    {
        return CodeFixTestRunner.NoFixAsync<InlineInterpolatedThrowAnalyzer, InlineInterpolatedThrowCodeFixProvider>(
            source,
            CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_UsesInstanceHelperWhenTheMessageNamesThis()
    {
        return VerifyFixAsync(ThisMessageSource, ThisMessageFixed);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_SkipsLambdaAndLocalFunctionWhenLookingForYield()
    {
        return VerifyFixAsync(NestedFunctionsSource, NestedFunctionsFixed);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheMethodIsAnIterator()
    {
        return VerifyNoFixAsync(IteratorSource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_UsesStaticHelperWhenMessageUsesASelfContainedInstanceMember()
    {
        return VerifyFixAsync(StaticInstanceSource, StaticInstanceFixed);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenThePreprocessorDirectiveSitsInsideTheThrow()
    {
        return VerifyNoFixAsync(DirectiveSource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenEveryHelperNameIsTaken()
    {
        return VerifyNoFixAsync(ExhaustedHelperNamesSource());
    }
}
