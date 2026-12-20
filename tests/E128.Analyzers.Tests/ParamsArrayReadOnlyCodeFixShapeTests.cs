using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ParamsArrayReadOnlyCodeFixShapeTests
{
    private const string NoSpanSource = """
        class C
        {
            private void M({|E128340:params int[] values|})
            {
                _ = values.Length;
            }
        }
        """;

    private const string ArrayExtensionSource = """
        static class Extensions
        {
            public static int First(this int[] array)
            {
                return array[0];
            }
        }

        class C
        {
            private int M({|E128340:params int[] values|})
            {
                return values.First();
            }
        }
        """;

    private const string SpanLocalSource = """
        using System;

        class C
        {
            private int M({|E128340:params int[] values|})
            {
                ReadOnlySpan<int> view = values;
                return view.Length;
            }
        }
        """;

    private const string SpanLocalFixed = """
        using System;

        class C
        {
            private int M(params ReadOnlySpan<int> values)
            {
                ReadOnlySpan<int> view = values;
                return view.Length;
            }
        }
        """;

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheReferenceSetHasNoReadOnlySpan()
    {
        return CodeFixTestRunner.NoFixAsync<
            ParamsArrayReadOnlyAnalyzer,
            ParamsArrayReadOnlyCodeFixProvider>(
            NoSpanSource,
            references: ReferenceAssemblies.NetStandard.NetStandard20);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAnExtensionMethodTakesTheArrayType()
    {
        return CodeFixTestRunner.NoFixAsync<
            ParamsArrayReadOnlyAnalyzer,
            ParamsArrayReadOnlyCodeFixProvider>(
            ArrayExtensionSource,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_KeepsAnImplicitSpanConversion()
    {
        return CodeFixTestRunner.RunAsync<
            ParamsArrayReadOnlyAnalyzer,
            ParamsArrayReadOnlyCodeFixProvider>(
            SpanLocalSource,
            SpanLocalFixed,
            options: CodeFixTestRunner.StrictWarnings);
    }
}
