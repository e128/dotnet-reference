using System.Threading.Tasks;
using E128.Analyzers.Design;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class UnionSwitchNullArmAnalyzerTests
{
    private static Task VerifyAsync(string code, DiagnosticResult[]? expected = null)
    {
        return AnalyzerTestRunner.VerifyAsync<UnionSwitchNullArmAnalyzer>(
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
    public Task Reports_WhenAnExhaustiveUnionSwitchHasNoNullArm()
    {
        return VerifyAsync(
            UnionSource + """

            internal static class Switcher
            {
                internal static int Switch(GreetingResult result)
                {
                    return result {|E128436:switch|}
                    {
                        Greeting => 1,
                        GreetingError => 2
                    };
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheSwitchHasANullArm()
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
                        null => 0
                    };
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnOrPatternOrParenthesizedPatternHandlesNull()
    {
        return VerifyAsync(
            UnionSource + """

            internal static class Switcher
            {
                internal static int OrNull(GreetingResult result)
                {
                    return result switch
                    {
                        Greeting or null => 1,
                        GreetingError => 2
                    };
                }

                internal static int ParenthesizedNull(GreetingResult result)
                {
                    return result switch
                    {
                        Greeting => 1,
                        GreetingError => 2,
                        (null) => 0
                    };
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheOnlyCatchAllHasAWhenClause()
    {
        return VerifyAsync(
            UnionSource + """

            internal static class Switcher
            {
                internal static int Switch(GreetingResult result)
                {
                    return result {|E128436:switch|}
                    {
                        Greeting => 1,
                        GreetingError => 2,
                        _ when result.GetHashCode() > 0 => 0
                    };
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheSwitchHasADiscardArm()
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

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheSwitchHasAThrowingDiscardArm()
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
                        _ => throw new System.InvalidOperationException()
                    };
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheSwitchOmitsACase()
    {
        return VerifyAsync(
            UnionSource + """

            internal static class Switcher
            {
                internal static int Switch(GreetingResult result)
                {
                    return result switch
                    {
                        Greeting => 1
                    };
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAClosedHierarchySwitchHasNoNullArm()
    {
        return VerifyAsync(
            ClosedShapeSource + """

            internal static class Switcher
            {
                internal static int Switch(Shape shape)
                {
                    return shape {|E128436:switch|}
                    {
                        Circle => 1,
                        Square => 2
                    };
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheTypeIsNotAUnionOrClosedType()
    {
        return VerifyAsync(
            """
            internal static class Switcher
            {
                internal static int Switch(int value)
                {
                    return value switch
                    {
                        0 => 1,
                        _ => 2
                    };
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
                    return shape switch
                    {
                        Circle => 1,
                        _ => 0
                    };
                }
            }
            """);
    }
}
