using System;
using System.Threading.Tasks;
using E128.Analyzers.Design;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class UnionSwitchDiscardArmCodeFixHierarchyShapeTests
{
    private const string MarkedDiscard = "{|E128220:_|}";

    private const string GenericLeafSource =
        """
        internal closed class Shape
        {
        }

        internal sealed class Circle : Shape
        {
        }

        internal sealed class Wrapper<T> : Shape
        {
        }
        """;

    private const string NestedClosedSource =
        """
        internal closed class Shape
        {
        }

        internal sealed class Circle : Shape
        {
        }

        internal closed class Polygon : Shape
        {
        }

        internal sealed class Triangle : Polygon
        {
        }
        """;

    private const string GenericNestedLeafSource =
        """
        internal closed class Shape
        {
        }

        internal sealed class Circle : Shape
        {
        }

        internal closed class Polygon : Shape
        {
        }

        internal sealed class Wrapper<T> : Polygon
        {
        }
        """;

    private const string FlatClosedSource =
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

    private static Task RunAsync(
        string code,
        string fixedCode,
        DiagnosticResult[]? fixedExpected = null)
    {
        return CodeFixTestRunner.RunAsync<UnionSwitchDiscardArmAnalyzer, UnionSwitchDiscardArmCodeFixProvider>(
            code,
            fixedCode,
            options: CodeFixTestRunner.StrictWarnings with
            {
                FixedExpected = fixedExpected,
                Sources = [UnionTestRuntime.StubSource],
                LanguageVersion = LanguageVersion.Preview,
                SuppressedDiagnosticIds = ["RSEXPERIMENTAL006"]
            });
    }

    private static Task NoFixAsync(string markedCode, int diagnosticLine, int compilerLine, string baseType)
    {
        var source = markedCode.Replace(MarkedDiscard, "_", StringComparison.Ordinal);
        var expected = new[]
        {
            DiagnosticResult.CompilerError("CS9383")
                .WithSpan(compilerLine, 23, compilerLine, 30)
                .WithArguments("Wrapper<T>", "T", baseType),
            new DiagnosticResult(UnionSwitchDiscardArmAnalyzer.DiagnosticId, DiagnosticSeverity.Warning)
                .WithSpan(diagnosticLine, 13, diagnosticLine, 14)
                .WithArguments("Shape", "_"),
        };
        return CodeFixTestRunner.RunAsync<UnionSwitchDiscardArmAnalyzer, UnionSwitchDiscardArmCodeFixProvider>(
            source,
            source,
            expected: expected,
            options: CodeFixTestRunner.StrictWarnings with
            {
                FixedExpected = expected,
                Sources = [UnionTestRuntime.StubSource],
                LanguageVersion = LanguageVersion.Preview,
                SuppressedDiagnosticIds = ["RSEXPERIMENTAL006"]
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAClosedDescendantIsGeneric()
    {
        return NoFixAsync(
            GenericLeafSource + """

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
            19, 9, "Shape");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenANestedClosedDescendantIsGeneric()
    {
        return NoFixAsync(
            GenericNestedLeafSource + """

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
            23, 13, "Polygon");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AddsTheLeafOfANestedClosedDescendant()
    {
        return RunAsync(
            NestedClosedSource + """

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
            NestedClosedSource + """

                                 internal static class Switcher
                                 {
                                     internal static int Switch(Shape shape)
                                     {
                                         return shape switch
                                         {
                                             Circle => 1,
                                             Triangle => 0,
                                             null => 0
                                         };
                                     }
                                 }
                                 """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ReadsTheTypeOfADeclarationPatternArm()
    {
        return RunAsync(
            FlatClosedSource + """

                               internal static class Switcher
                               {
                                   internal static int Switch(Shape shape)
                                   {
                                       return shape switch
                                       {
                                           Circle circle => circle.GetHashCode(),
                                           {|E128220:_|} => 0
                                       };
                                   }
                               }
                               """,
            FlatClosedSource + """

                               internal static class Switcher
                               {
                                   internal static int Switch(Shape shape)
                                   {
                                       return shape switch
                                       {
                                           Circle circle => circle.GetHashCode(),
                                           Square => 0,
                                           null => 0
                                       };
                                   }
                               }
                               """);
    }
}
