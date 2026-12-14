using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ParamsArrayReadOnlyCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<
            ParamsArrayReadOnlyAnalyzer,
            ParamsArrayReadOnlyCodeFixProvider>(
            source,
            fixedCode,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ChangesTheParameterToReadOnlySpan()
    {
        return VerifyFixAsync(
            """
            using System;

            class C
            {
                private void M({|E128340:params int[] values|})
                {
                    foreach (var value in values)
                    {
                        _ = value;
                    }
                }
            }
            """,
            """
            using System;

            class C
            {
                private void M(params ReadOnlySpan<int> values)
                {
                    foreach (var value in values)
                    {
                        _ = value;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheParameterCarriesAnAttribute()
    {
        return CodeFixTestRunner.NoFixAsync<
            ParamsArrayReadOnlyAnalyzer,
            ParamsArrayReadOnlyCodeFixProvider>(
            """
            using System;

            class C
            {
                private void M({|E128340:[System.Runtime.InteropServices.Optional] params int[] values|})
                {
                    _ = values.Length;
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheArrayFlowsToAnEnumerableCall()
    {
        return CodeFixTestRunner.NoFixAsync<
            ParamsArrayReadOnlyAnalyzer,
            ParamsArrayReadOnlyCodeFixProvider>(
            """
            using System.Linq;

            class C
            {
                private void M({|E128340:params int[] values|})
                {
                    _ = values.Select(value => value).ToArray();
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheArrayCallsAnArrayOnlyMember()
    {
        return CodeFixTestRunner.NoFixAsync<
            ParamsArrayReadOnlyAnalyzer,
            ParamsArrayReadOnlyCodeFixProvider>(
            """
            class C
            {
                private void M({|E128340:params int[] values|})
                {
                    _ = values.Clone();
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheArrayIsAssignedToAnArrayLocal()
    {
        return CodeFixTestRunner.NoFixAsync<
            ParamsArrayReadOnlyAnalyzer,
            ParamsArrayReadOnlyCodeFixProvider>(
            """
            class C
            {
                private void M({|E128340:params int[] values|})
                {
                    int[] copy = values;
                    _ = copy;
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_WhenTheArrayIsIndexed()
    {
        return VerifyFixAsync(
            """
            class C
            {
                private void M({|E128340:params int[] values|})
                {
                    _ = values[0];
                }
            }
            """,
            """
            using System;

            class C
            {
                private void M(params ReadOnlySpan<int> values)
                {
                    _ = values[0];
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_AddsTheSystemUsing()
    {
        return VerifyFixAsync(
            """
            class C
            {
                private void M({|E128340:params int[] values|})
                {
                    _ = values.Length;
                }
            }
            """,
            """
            using System;

            class C
            {
                private void M(params ReadOnlySpan<int> values)
                {
                    _ = values.Length;
                }
            }
            """);
    }
}
