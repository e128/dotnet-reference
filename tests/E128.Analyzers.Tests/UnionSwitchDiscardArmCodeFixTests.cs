using System;
using System.Threading.Tasks;
using E128.Analyzers.Design;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class UnionSwitchDiscardArmCodeFixTests
{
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

    private const string PolygonShapeSource =
        """
        internal closed class Shape
        {
        }

        internal sealed class Circle : Shape
        {
        }

        internal class Polygon : Shape
        {
        }

        internal sealed class Triangle : Polygon
        {
        }
        """;

    private const string GenericClosedSource =
        """
        internal closed class Box<T>
        {
        }

        internal sealed class IntBox : Box<int>
        {
        }
        """;

    private const string EmptyClosedSource =
        """
        internal closed class Lonely
        {
        }
        """;

    private const string MarkedDiscard = "{|E128220:_|}";

    private static Task NoFixAsync(string markedCode, int line, string typeName)
    {
        return RunAsync(
            markedCode,
            markedCode.Replace(MarkedDiscard, "_", StringComparison.Ordinal),
            fixedExpected:
            [
                new DiagnosticResult(
                        UnionSwitchDiscardArmAnalyzer.DiagnosticId,
                        DiagnosticSeverity.Warning)
                    .WithSpan(line, 13, line, 14)
                    .WithArguments(typeName, "_")
            ]);
    }

    private static Task RunAsync(
        string code,
        string fixedCode,
        DiagnosticResult[]? expected = null,
        DiagnosticResult[]? fixedExpected = null)
    {
        return CodeFixTestRunner.RunAsync<UnionSwitchDiscardArmAnalyzer, UnionSwitchDiscardArmCodeFixProvider>(
            code,
            fixedCode,
            expected: expected,
            options: new CodeFixTestOptions
            {
                FixedExpected = fixedExpected,
                Sources = [UnionTestRuntime.StubSource],
                LanguageVersion = LanguageVersion.Preview,
                SuppressedDiagnosticIds = ["RSEXPERIMENTAL006"]
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ReplacesDiscardArmWithNullArm()
    {
        return RunAsync(
            UnionSource + """

                          internal static class Switcher
                          {
                              internal static int Switch(GreetingResult result)
                              {
                                  return result switch
                                  {
                                      Greeting => 1,
                                      GreetingError => 2,
                                      {|E128220:_|} => 0
                                  };
                              }
                          }
                          """,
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
    public Task AddsTheMissingUnionCaseBeforeTheNullArm()
    {
        return RunAsync(
            UnionSource + """

                          internal static class Switcher
                          {
                              internal static int Switch(GreetingResult result)
                              {
                                  return result switch
                                  {
                                      Greeting => 1,
                                      {|E128220:_|} => 0
                                  };
                              }
                          }
                          """,
            UnionSource + """

                          internal static class Switcher
                          {
                              internal static int Switch(GreetingResult result)
                              {
                                  return result switch
                                  {
                                      Greeting => 1,
                                      GreetingError => 0,
                                      null => 0
                                  };
                              }
                          }
                          """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AddsTheMissingClosedLeafBeforeTheNullArm()
    {
        return RunAsync(
            ClosedShapeSource + """

                                internal static class Switcher
                                {
                                    internal static int Switch(Shape shape)
                                    {
                                        return shape switch
                                        {
                                            Circle => 1,
                                            {|E128220:_|} => 0
                                        };
                                    }
                                }
                                """,
            ClosedShapeSource + """

                                internal static class Switcher
                                {
                                    internal static int Switch(Shape shape)
                                    {
                                        return shape switch
                                        {
                                            Circle => 1,
                                            Square => 0,
                                            null => 0
                                        };
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheCatchAllArmIsGuarded()
    {
        return RunAsync(
            UnionSource + """

                          internal static class Switcher
                          {
                              internal static bool Allow() => true;

                              internal static int Switch(GreetingResult result)
                              {
                                  switch (result)
                                  {
                                      case Greeting: return 1;
                                      case GreetingError: return 2;
                                      case {|E128220:var _|} when Allow(): return 3;
                                  }

                                  return 0;
                              }
                          }
                          """,
            UnionSource + """

                          internal static class Switcher
                          {
                              internal static bool Allow() => true;

                              internal static int Switch(GreetingResult result)
                              {
                                  switch (result)
                                  {
                                      case Greeting: return 1;
                                      case GreetingError: return 2;
                                      case var _ when Allow(): return 3;
                                  }

                                  return 0;
                              }
                          }
                          """,
            fixedExpected:
            [
                new DiagnosticResult(
                        UnionSwitchDiscardArmAnalyzer.DiagnosticId,
                        DiagnosticSeverity.Warning)
                    .WithSpan(16, 18, 16, 23)
                    .WithArguments("GreetingResult", "var")
            ]);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheCatchAllArmBindsAValue()
    {
        return RunAsync(
            UnionSource + """

                          internal static class Switcher
                          {
                              internal static int Switch(GreetingResult result)
                              {
                                  switch (result)
                                  {
                                      case Greeting: return 1;
                                      case GreetingError: return 2;
                                      case {|E128220:var _|}: return 3;
                                  }

                                  return 0;
                              }
                          }
                          """,
            UnionSource + """

                          internal static class Switcher
                          {
                              internal static int Switch(GreetingResult result)
                              {
                                  switch (result)
                                  {
                                      case Greeting: return 1;
                                      case GreetingError: return 2;
                                      case var _: return 3;
                                  }

                                  return 0;
                              }
                          }
                          """,
            fixedExpected:
            [
                new DiagnosticResult(
                        UnionSwitchDiscardArmAnalyzer.DiagnosticId,
                        DiagnosticSeverity.Warning)
                    .WithSpan(14, 18, 14, 23)
                    .WithArguments("GreetingResult", "var")
            ]);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AddsTheCaseTypeAfterAGuardedArmThatDoesNotCoverIt()
    {
        return RunAsync(
            ClosedShapeSource + """

                                internal static class Switcher
                                {
                                    internal static bool Allow() => true;

                                    internal static int Switch(Shape shape)
                                    {
                                        return shape switch
                                        {
                                            Circle when Allow() => 1,
                                            Square => 2,
                                            {|E128220:_|} => 0
                                        };
                                    }
                                }
                                """,
            ClosedShapeSource + """

                                internal static class Switcher
                                {
                                    internal static bool Allow() => true;

                                    internal static int Switch(Shape shape)
                                    {
                                        return shape switch
                                        {
                                            Circle when Allow() => 1,
                                            Square => 2,
                                            Circle => 0,
                                            null => 0
                                        };
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AddsTheCaseTypeWhenAConstantArmOnlyMatchesOneValue()
    {
        return RunAsync(
            UnionSource + """

                          internal static class Switcher
                          {
                              internal static int Switch(GreetingResult result)
                              {
                                  return result switch
                                  {
                                      Greeting.Hello => 1,
                                      GreetingError => 2,
                                      {|E128220:_|} => 0
                                  };
                              }
                          }
                          """,
            UnionSource + """

                          internal static class Switcher
                          {
                              internal static int Switch(GreetingResult result)
                              {
                                  return result switch
                                  {
                                      Greeting.Hello => 1,
                                      GreetingError => 2,
                                      Greeting => 0,
                                      null => 0
                                  };
                              }
                          }
                          """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AddsNoArmForCaseTypesCoveredByAnOrPattern()
    {
        return RunAsync(
            ClosedShapeSource + """

                                internal static class Switcher
                                {
                                    internal static int Switch(Shape shape)
                                    {
                                        return shape switch
                                        {
                                            Circle or Square => 1,
                                            {|E128220:_|} => 0
                                        };
                                    }
                                }
                                """,
            ClosedShapeSource + """

                                internal static class Switcher
                                {
                                    internal static int Switch(Shape shape)
                                    {
                                        return shape switch
                                        {
                                            Circle or Square => 1,
                                            null => 0
                                        };
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AddsTheCaseTypeAnOrPatternDoesNotCover()
    {
        return RunAsync(
            PolygonShapeSource + """

                                 internal static class Switcher
                                 {
                                     internal static int Switch(Shape shape)
                                     {
                                         return shape switch
                                         {
                                             Circle or Triangle => 1,
                                             {|E128220:_|} => 0
                                         };
                                     }
                                 }
                                 """,
            PolygonShapeSource + """

                                 internal static class Switcher
                                 {
                                     internal static int Switch(Shape shape)
                                     {
                                         return shape switch
                                         {
                                             Circle or Triangle => 1,
                                             Polygon => 0,
                                             null => 0
                                         };
                                     }
                                 }
                                 """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ReadsThroughAParenthesizedPattern()
    {
        return RunAsync(
            ClosedShapeSource + """

                                internal static class Switcher
                                {
                                    internal static int Switch(Shape shape)
                                    {
                                        return shape switch
                                        {
                                            (Circle) => 1,
                                            {|E128220:_|} => 0
                                        };
                                    }
                                }
                                """,
            ClosedShapeSource + """

                                internal static class Switcher
                                {
                                    internal static int Switch(Shape shape)
                                    {
                                        return shape switch
                                        {
                                            (Circle) => 1,
                                            Square => 0,
                                            null => 0
                                        };
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAnArmUsesAnAndPattern()
    {
        return NoFixAsync(
            ClosedShapeSource + """

                                internal static class Switcher
                                {
                                    internal static int Switch(Shape shape)
                                    {
                                        return shape switch
                                        {
                                            Circle => 1,
                                            Square and Square => 2,
                                            {|E128220:_|} => 0
                                        };
                                    }
                                }
                                """,
            20,
            "Shape");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAnArmUsesANotPattern()
    {
        return NoFixAsync(
            ClosedShapeSource + """

                                internal static class Switcher
                                {
                                    internal static int Switch(Shape shape)
                                    {
                                        return shape switch
                                        {
                                            Circle => 1,
                                            not null => 2,
                                            {|E128220:_|} => 0
                                        };
                                    }
                                }
                                """,
            20,
            "Shape");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAnArmUsesATypedPropertyPattern()
    {
        return NoFixAsync(
            ClosedShapeSource + """

                                internal static class Switcher
                                {
                                    internal static int Switch(Shape shape)
                                    {
                                        return shape switch
                                        {
                                            Circle => 1,
                                            Square { } => 2,
                                            {|E128220:_|} => 0
                                        };
                                    }
                                }
                                """,
            20,
            "Shape");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAnArmUsesAnEmptyPropertyPattern()
    {
        return NoFixAsync(
            ClosedShapeSource + """

                                internal static class Switcher
                                {
                                    internal static int Switch(Shape shape)
                                    {
                                        return shape switch
                                        {
                                            Circle => 1,
                                            { } => 2,
                                            {|E128220:_|} => 0
                                        };
                                    }
                                }
                                """,
            20,
            "Shape");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AddsTheNonClosedIntermediateAsACaseType()
    {
        return RunAsync(
            PolygonShapeSource + """

                                 internal static class Switcher
                                 {
                                     internal static int Switch(Shape shape)
                                     {
                                         return shape switch
                                         {
                                             Circle => 1,
                                             Triangle => 2,
                                             {|E128220:_|} => 0
                                         };
                                     }
                                 }
                                 """,
            PolygonShapeSource + """

                                 internal static class Switcher
                                 {
                                     internal static int Switch(Shape shape)
                                     {
                                         return shape switch
                                         {
                                             Circle => 1,
                                             Triangle => 2,
                                             Polygon => 0,
                                             null => 0
                                         };
                                     }
                                 }
                                 """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AddsNoArmForADescendantThatAnExistingArmSubsumes()
    {
        return RunAsync(
            PolygonShapeSource + """

                                 internal static class Switcher
                                 {
                                     internal static int Switch(Shape shape)
                                     {
                                         return shape switch
                                         {
                                             Polygon => 1,
                                             {|E128220:_|} => 0
                                         };
                                     }
                                 }
                                 """,
            PolygonShapeSource + """

                                 internal static class Switcher
                                 {
                                     internal static int Switch(Shape shape)
                                     {
                                         return shape switch
                                         {
                                             Polygon => 1,
                                             Circle => 0,
                                             null => 0
                                         };
                                     }
                                 }
                                 """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UsesOnlyTheNearestEnclosingSwitchForCoverage()
    {
        return RunAsync(
            ClosedShapeSource + """

                                internal static class Switcher
                                {
                                    internal static int Switch(Shape shape)
                                    {
                                        switch (shape)
                                        {
                                            case Square:
                                                return 2;
                                            default:
                                                return shape switch
                                                {
                                                    Circle => 1,
                                                    {|E128220:_|} => 0
                                                };
                                        }
                                    }
                                }
                                """,
            ClosedShapeSource + """

                                internal static class Switcher
                                {
                                    internal static int Switch(Shape shape)
                                    {
                                        switch (shape)
                                        {
                                            case Square:
                                                return 2;
                                            default:
                                                return shape switch
                                                {
                                                    Circle => 1,
                                                    Square => 0,
                                                    null => 0
                                                };
                                        }
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AddsEveryMissingCaseTypeInDeclarationOrder()
    {
        return RunAsync(
            ClosedShapeSource + """

                                internal static class Switcher
                                {
                                    internal static int Switch(Shape shape)
                                    {
                                        return shape switch
                                        {
                                            {|E128220:_|} => 0
                                        };
                                    }
                                }
                                """,
            ClosedShapeSource + """

                                internal static class Switcher
                                {
                                    internal static int Switch(Shape shape)
                                    {
                                        return shape switch
                                        {
                                            Circle => 0,
                                            Square => 0,
                                            null => 0
                                        };
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AddsTheMissingCaseTypeForANullableReceiver()
    {
        return RunAsync(
            ClosedShapeSource + """

                                #nullable enable
                                internal static class Switcher
                                {
                                    internal static int Switch(Shape? shape)
                                    {
                                        return shape switch
                                        {
                                            Circle => 1,
                                            {|E128220:_|} => 0
                                        };
                                    }
                                }
                                """,
            ClosedShapeSource + """

                                #nullable enable
                                internal static class Switcher
                                {
                                    internal static int Switch(Shape? shape)
                                    {
                                        return shape switch
                                        {
                                            Circle => 1,
                                            Square => 0,
                                            null => 0
                                        };
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task KeepsTheCommentOnTheNullArmOnly()
    {
        return RunAsync(
            ClosedShapeSource + """

                                internal static class Switcher
                                {
                                    internal static int Switch(Shape shape)
                                    {
                                        return shape switch
                                        {
                                            Circle => 1,
                                            // fallback
                                            {|E128220:_|} => 0
                                        };
                                    }
                                }
                                """,
            ClosedShapeSource + """

                                internal static class Switcher
                                {
                                    internal static int Switch(Shape shape)
                                    {
                                        return shape switch
                                        {
                                            Circle => 1,
                                            Square => 0,
                                            // fallback
                                            null => 0
                                        };
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheClosedBaseIsGeneric()
    {
        return NoFixAsync(
            GenericClosedSource + """

                                  internal static class Switcher
                                  {
                                      internal static int Switch(Box<int> box)
                                      {
                                          return box switch
                                          {
                                              IntBox => 1,
                                              {|E128220:_|} => 0
                                          };
                                      }
                                  }
                                  """,
            15,
            "Box");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheClosedTypeHasNoDescendant()
    {
        return NoFixAsync(
            EmptyClosedSource + """

                                internal static class Switcher
                                {
                                    internal static int Switch(Lonely lonely)
                                    {
                                        return lonely switch
                                        {
                                            {|E128220:_|} => 0
                                        };
                                    }
                                }
                                """,
            10,
            "Lonely");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheDiscardArmIsGuarded()
    {
        return NoFixAsync(
            ClosedShapeSource + """

                                internal static class Switcher
                                {
                                    internal static bool Allow() => true;

                                    internal static int Switch(Shape shape)
                                    {
                                        return shape switch
                                        {
                                            Circle => 1,
                                            {|E128220:_|} when Allow() => 0
                                        };
                                    }
                                }
                                """,
            21,
            "Shape");
    }
}
