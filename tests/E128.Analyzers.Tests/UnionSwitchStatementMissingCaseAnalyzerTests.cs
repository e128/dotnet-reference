using System.Threading.Tasks;
using E128.Analyzers.Design;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class UnionSwitchStatementMissingCaseAnalyzerTests
{
    private static Task VerifyAsync(string code, DiagnosticResult[]? expected = null)
    {
        return AnalyzerTestRunner.VerifyAsync<UnionSwitchStatementMissingCaseAnalyzer>(
            code,
            expected,
            new AnalyzerTestOptions
            {
                LanguageVersion = LanguageVersion.Preview,
                Sources = [UnionTestRuntime.StubSource],
                SuppressedDiagnosticIds = ["RSEXPERIMENTAL006"],
            });
    }

    private const string UnionSource =
        """
        enum Greeting { Hello }
        enum GreetingError { NotSubscribed, NotAllowed }
        union GreetingResult(Greeting, GreetingError)
        {
        }
        """;

    private const string ClosedShapeSource =
        """
        internal closed class Shape
        {
        }

        internal sealed class Circle : Shape
        {
        }

        internal sealed class Square : Shape
        {
        }
        """;

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAUnionCaseIsMissing()
    {
        return VerifyAsync(
            UnionSource + """

            internal static class Switcher
            {
                internal static int Switch(GreetingResult result)
                {
                    {|E128435:switch|} (result)
                    {
                        case Greeting: return 1;
                    }

                    return 0;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenEveryUnionCaseIsHandled()
    {
        return VerifyAsync(
            UnionSource + """

            internal static class Switcher
            {
                internal static int Switch(GreetingResult result)
                {
                    switch (result)
                    {
                        case Greeting: return 1;
                        case GreetingError: return 2;
                    }

                    return 0;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheDefaultThrows()
    {
        return VerifyAsync(
            UnionSource + """

            internal static class Switcher
            {
                internal static int Switch(GreetingResult result)
                {
                    switch (result)
                    {
                        case Greeting: return 1;
                        default: throw new System.InvalidOperationException();
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheDefaultDoesNotThrow()
    {
        return VerifyAsync(
            UnionSource + """

            internal static class Switcher
            {
                internal static int Switch(GreetingResult result)
                {
                    {|E128435:switch|} (result)
                    {
                        case Greeting: return 1;
                        default: return 0;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheSwitchEndsInACatchAllPattern()
    {
        return VerifyAsync(
            UnionSource + """

            internal static class Switcher
            {
                internal static int Switch(GreetingResult result)
                {
                    switch (result)
                    {
                        case Greeting: return 1;
                        case var _: return 0;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheSwitchEndsInANullPattern()
    {
        return VerifyAsync(
            UnionSource + """

            internal static class Switcher
            {
                internal static int Switch(GreetingResult result)
                {
                    switch (result)
                    {
                        case Greeting: return 1;
                        case null: return 0;
                    }

                    return 0;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAClosedHierarchyCaseIsMissing()
    {
        return VerifyAsync(
            ClosedShapeSource + """

            internal static class Switcher
            {
                internal static int Switch(Shape shape)
                {
                    {|E128435:switch|} (shape)
                    {
                        case Circle: return 1;
                    }

                    return 0;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenEveryClosedHierarchyCaseIsHandled()
    {
        return VerifyAsync(
            ClosedShapeSource + """

            internal static class Switcher
            {
                internal static int Switch(Shape shape)
                {
                    switch (shape)
                    {
                        case Circle: return 1;
                        case Square: return 2;
                    }

                    return 0;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenADeclarationPatternHasAGuard()
    {
        return VerifyAsync(
            UnionSource + """

            internal static class Switcher
            {
                internal static int Switch(GreetingResult result, bool includeErrors)
                {
                    {|E128435:switch|} (result)
                    {
                        case Greeting _: return 1;
                        case GreetingError _ when includeErrors: return 2;
                    }

                    return 0;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAParenthesizedPatternCoversBothCases()
    {
        return VerifyAsync(
            ClosedShapeSource + """

            internal static class Switcher
            {
                internal static int Switch(Shape shape)
                {
                    switch (shape)
                    {
                        case (Circle or Square): return 1;
                    }

                    return 0;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenARecursivePatternMakesCoverageUncertain()
    {
        return VerifyAsync(
            ClosedShapeSource + """

            internal static class Switcher
            {
                internal static int Switch(Shape shape)
                {
                    switch (shape)
                    {
                        case Circle { }: return 1;
                    }

                    return 0;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheDefaultBlockEndsWithAThrow()
    {
        return VerifyAsync(
            UnionSource + """

            internal static class Switcher
            {
                internal static int Switch(GreetingResult result)
                {
                    switch (result)
                    {
                        case Greeting: return 1;
                        default: { throw new System.InvalidOperationException(); }
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBaseTypeIsOpen()
    {
        return VerifyAsync(
            """
            internal class Shape
            {
            }

            internal sealed class Circle : Shape
            {
            }

            internal static class Switcher
            {
                internal static int Switch(Shape shape)
                {
                    switch (shape)
                    {
                        case Circle: return 1;
                    }

                    return 0;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheSwitchIsAnExpression()
    {
        return VerifyAsync(
            UnionSource + """

            internal static class Switcher
            {
                internal static int Switch(GreetingResult result)
                {
                    return result switch
                    {
                        Greeting => 1,
                        GreetingError => 2,
                        _ => 0
                    };
                }
            }
            """);
    }
}
