using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;
using Xunit;
using static E128.Analyzers.Tests.ComplexityCeilingTestHarness;

namespace E128.Analyzers.Tests;

public sealed class ComplexityCeilingE128AnalyzerTests
{
    private const string NestedLoopCode = """
                                          class C
                                          {
                                              void M(string[] items)
                                              {
                                                  foreach (var a in items)
                                                  {
                                                      foreach (var b in items)
                                                      {
                                                          _ = a.Length + b.Length;
                                                      }
                                                  }
                                              }
                                          }
                                          """;

    private const string SortInLoopCode = """
                                          using System.Collections.Generic;
                                          class C
                                          {
                                              void M(List<int> items)
                                              {
                                                  foreach (var item in items)
                                                  {
                                                      items.Sort();
                                                  }
                                              }
                                          }
                                          """;

    private const string SuppressedNestedLoopCode = """
                                                    #pragma warning disable E128152
                                                    class C
                                                    {
                                                        void M(string[] items)
                                                        {
                                                            foreach (var a in items)
                                                            {
                                                                foreach (var b in items)
                                                                {
                                                                    _ = a.Length + b.Length;
                                                                }
                                                            }
                                                        }
                                                    }
                                                    """;

    private const string DepthThreeLoopCode = """
                                              class C
                                              {
                                                  void M(string[] items)
                                                  {
                                                      foreach (var a in items)
                                                      {
                                                          foreach (var b in items)
                                                          {
                                                              foreach (var c in items)
                                                              {
                                                                  _ = a.Length + b.Length + c.Length;
                                                              }
                                                          }
                                                      }
                                                  }
                                              }
                                              """;

    private const string LoopInsideLambdaLoopCode = """
                                                    class C
                                                    {
                                                        void M(string[] items)
                                                        {
                                                            foreach (var a in items)
                                                            {
                                                                System.Action act = () =>
                                                                {
                                                                    foreach (var b in items)
                                                                    {
                                                                        _ = a.Length + b.Length;
                                                                    }
                                                                };
                                                            }
                                                        }
                                                    }
                                                    """;

    private const string LoopInsideLocalFunctionLoopCode = """
                                                           class C
                                                           {
                                                               void M(string[] items)
                                                               {
                                                                   foreach (var a in items)
                                                                   {
                                                                       int Probe(int v)
                                                                       {
                                                                           for (var i = 0; i < v; i++)
                                                                           {
                                                                               _ = a.Length + i;
                                                                           }
                                                                           return v;
                                                                       }
                                                                       _ = Probe(items.Length);
                                                                   }
                                                               }
                                                           }
                                                           """;

    private const string BranchingRecursionCode = """
                                                  class C
                                                  {
                                                      int Fib(int n)
                                                      {
                                                          if (n < 2)
                                                          {
                                                              return n;
                                                          }
                                                          return Fib(n - 1) + Fib(n - 2);
                                                      }
                                                  }
                                                  """;

    private const string LocalDictionaryMemoizedRecursionCode = """
                                                                using System.Collections.Generic;
                                                                class C
                                                                {
                                                                    int Fib(int n)
                                                                    {
                                                                        var memo = new Dictionary<int, int>();
                                                                        if (memo.TryGetValue(n, out var value))
                                                                        {
                                                                            return value;
                                                                        }
                                                                        memo[n] = Fib(n - 1) + Fib(n - 2);
                                                                        return memo[n];
                                                                    }
                                                                }
                                                                """;

    private const string MemoizedRecursionCode = """
                                                 class C
                                                 {
                                                     int[] cache = new int[64];

                                                     int Fib(int n)
                                                     {
                                                         if (n < 2)
                                                         {
                                                             return n;
                                                         }
                                                         cache[n] = Fib(n - 1) + Fib(n - 2);
                                                         return cache[n];
                                                     }
                                                 }
                                                 """;

    private const string ConstantInnerLoopCode = """
                                                 class C
                                                 {
                                                     void M(string[] items)
                                                     {
                                                         foreach (var a in items)
                                                         {
                                                             for (var i = 0; i < 4; i++)
                                                             {
                                                                 _ = a.Length + i;
                                                             }
                                                         }
                                                     }
                                                 }
                                                 """;

    private const string ConstantCollectionLoopCode = """
                                                      class C
                                                      {
                                                          void M()
                                                          {
                                                              foreach (var a in new[] { 1, 2, 3 })
                                                              {
                                                                  foreach (var b in new[] { 4, 5 })
                                                                  {
                                                                      _ = a + b;
                                                                  }
                                                              }
                                                          }
                                                      }
                                                      """;

    private const string DivisiveRecursionCode = """
                                                 class C
                                                 {
                                                     int Count(int n)
                                                     {
                                                         return n < 2 ? n : Count(n / 2) + Count(n / 2);
                                                     }
                                                 }
                                                 """;

    private const string WriteOnlyCacheRecursionCode = """
                                                       class C
                                                       {
                                                           int[] cache = new int[64];

                                                           int Fib(int n)
                                                           {
                                                               if (n < 2)
                                                               {
                                                                   return n;
                                                               }
                                                               cache[n] = Fib(n - 1) + Fib(n - 2);
                                                               return 0;
                                                           }
                                                       }
                                                       """;

    private const string CoordinateLoopCode = """
                                              class C
                                              {
                                                  void M(string[][] rows)
                                                  {
                                                      foreach (var row in rows)
                                                      {
                                                          foreach (var cell in row)
                                                          {
                                                              _ = cell;
                                                          }
                                                      }
                                                  }
                                              }
                                              """;

    private const string IndexedCoordinateLoopCode = """
                                                     class C
                                                     {
                                                         void M(string[][] rows)
                                                         {
                                                             foreach (var row in rows)
                                                             {
                                                                 for (var i = 0; i < row.Length; i++)
                                                                 {
                                                                     _ = row[i];
                                                                 }
                                                             }
                                                         }
                                                     }
                                                     """;

    private const string ForHeaderCoordinateLoopCode = """
                                                      class C
                                                      {
                                                          void M(string[][] rows)
                                                          {
                                                              for (var i = 0; i < rows.Length; i++)
                                                              {
                                                                  foreach (var cell in rows[i])
                                                                  {
                                                                      _ = cell;
                                                                  }
                                                              }
                                                          }
                                                      }
                                                      """;

    private const string TriangularLoopCode = """
                                              class C
                                              {
                                                  void M(string[] items)
                                                  {
                                                      for (var i = 0; i < items.Length; i++)
                                                      {
                                                          for (var j = 0; j < i; j++)
                                                          {
                                                              _ = items[i].Length + items[j].Length;
                                                          }
                                                      }
                                                  }
                                              }
                                              """;

    private const string FixedStaticArrayCode = """
                                                class C
                                                {
                                                    private static readonly string[] Names = { "a", "b" };
                                                    private static readonly string[] Kinds = { "x", "y" };

                                                    void M(string[] items)
                                                    {
                                                        foreach (var item in items)
                                                        {
                                                            foreach (var name in Names)
                                                            {
                                                                foreach (var kind in Kinds)
                                                                {
                                                                    _ = item + name + kind;
                                                                }
                                                            }
                                                        }
                                                    }
                                                }
                                                """;

    private const string FixedStaticArrayForLoopCode = """
                                                       class C
                                                       {
                                                           private static readonly string[] Names = { "a", "b" };

                                                           void M(string[] items)
                                                           {
                                                               foreach (var item in items)
                                                               {
                                                                   for (var i = 0; i < Names.Length; i++)
                                                                   {
                                                                       _ = item + Names[i];
                                                                   }
                                                               }
                                                           }
                                                       }
                                                       """;

    private const string MutableStaticCollectionCode = """
                                                       using System.Collections.Generic;

                                                       class C
                                                       {
                                                           private static List<string> Names = new() { "a", "b" };

                                                           void M(string[] items)
                                                           {
                                                               foreach (var item in items)
                                                               {
                                                                   foreach (var name in Names)
                                                                   {
                                                                       _ = item + name;
                                                                   }
                                                               }
                                                           }
                                                       }
                                                       """;

    private const string ComputedStaticArrayCode = """
                                                   class C
                                                   {
                                                       private static readonly string[] Names = Load();

                                                       static string[] Load() => new[] { "a", "b" };

                                                       void M(string[] items)
                                                       {
                                                           foreach (var item in items)
                                                           {
                                                               foreach (var name in Names)
                                                               {
                                                                   _ = item + name;
                                                               }
                                                           }
                                                       }
                                                   }
                                                   """;

    private const string ClaimedAncestorWalkCode = """
                                                   using System.Collections.Generic;

                                                   class Node
                                                   {
                                                       public List<Node> Children { get; } = new();
                                                       public Node Parent { get; set; }
                                                   }

                                                   class C
                                                   {
                                                       void Walk(Node start, List<string> output)
                                                       {
                                                           var claimed = new HashSet<Node>();
                                                           var node = start;

                                                           while (node != null)
                                                           {
                                                               if (!claimed.Add(node))
                                                               {
                                                                   break;
                                                               }

                                                               foreach (var child in node.Children)
                                                               {
                                                                   output.Add(child.ToString());
                                                               }

                                                               node = node.Parent;
                                                           }
                                                       }
                                                   }
                                                   """;

    private const string UnrelatedClaimCode = """
                                              using System.Collections.Generic;

                                              class Node
                                              {
                                                  public List<Node> Children { get; } = new();
                                                  public Node Parent { get; set; }
                                              }

                                              class C
                                              {
                                                  void Walk(Node start, List<Node> all, List<string> output)
                                                  {
                                                      var claimed = new HashSet<Node>();
                                                      var node = start;

                                                      while (node != null)
                                                      {
                                                          if (!claimed.Add(node))
                                                          {
                                                              break;
                                                          }

                                                          foreach (var other in all)
                                                          {
                                                              output.Add(other.ToString());
                                                          }

                                                          node = node.Parent;
                                                      }
                                                  }
                                              }
                                              """;

    [Fact]
    [Trait("Category", "CI")]
    public Task ComplexityCeilingAnalyzer_FlagsNestedLoop_WhenDepthExceedsCeiling()
    {
        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(NestedLoopCode,
            new DiagnosticResult("E128152", DiagnosticSeverity.Warning)
                .WithLocation(7, 13));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComplexityCeilingAnalyzer_Silent_WhenExistingRuleCoversShape()
    {
        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(SortInLoopCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComplexityCeilingAnalyzer_UsesCeilingOption_WhenEditorconfigSetsTier()
    {
        return VerifyWithCeilingAsync("quadratic", NestedLoopCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComplexityCeilingAnalyzer_FlagsBranchingRecursion_WhenNoMemoization()
    {
        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(BranchingRecursionCode,
            new DiagnosticResult("E128152", DiagnosticSeverity.Warning)
                .WithLocation(3, 5));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComplexityCeilingAnalyzer_Silent_WhenRecursionMemoizes()
    {
        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(MemoizedRecursionCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComplexityCeilingAnalyzer_FallsBackToDefault_WhenOptionMalformed()
    {
        return VerifyWithCeilingAsync("not-a-tier", NestedLoopCode,
            new DiagnosticResult("E128152", DiagnosticSeverity.Warning)
                .WithLocation(7, 13));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComplexityCeilingAnalyzer_Silent_WhenPragmaDisablesDiagnostic()
    {
        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(SuppressedNestedLoopCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComplexityCeilingAnalyzer_ReportsDepthThreeNesting_AtMiddleAndInnerLoops()
    {
        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(DepthThreeLoopCode,
            new DiagnosticResult("E128152", DiagnosticSeverity.Warning)
                .WithLocation(7, 13),
            new DiagnosticResult("E128152", DiagnosticSeverity.Warning)
                .WithLocation(9, 17));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComplexityCeilingAnalyzer_FiresAtLinearithmicCeiling_WhenDepthTwoLoopsPresent()
    {
        return VerifyWithCeilingAsync("linearithmic", NestedLoopCode,
            new DiagnosticResult("E128152", DiagnosticSeverity.Warning)
                .WithLocation(7, 13));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComplexityCeilingAnalyzer_QuadraticCeiling_StillFlagsDepthThreeLoop()
    {
        return VerifyWithCeilingAsync("quadratic", DepthThreeLoopCode,
            new DiagnosticResult("E128152", DiagnosticSeverity.Warning)
                .WithLocation(9, 17));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComplexityCeilingAnalyzer_Silent_WhenLoopLivesOnlyInsideLambda()
    {
        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(LoopInsideLambdaLoopCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComplexityCeilingAnalyzer_Silent_WhenLoopLivesOnlyInsideLocalFunction()
    {
        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(LoopInsideLocalFunctionLoopCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComplexityCeilingAnalyzer_Silent_WhenRecursionMemoizesIntoLocalDictionary()
    {
        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(LocalDictionaryMemoizedRecursionCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComplexityCeilingAnalyzer_Silent_WhenInnerLoopHasConstantBound()
    {
        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(ConstantInnerLoopCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComplexityCeilingAnalyzer_Silent_WhenLoopsRunOverConstantCollections()
    {
        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(ConstantCollectionLoopCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComplexityCeilingAnalyzer_Silent_WhenRecursionHalvesTheArgument()
    {
        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(DivisiveRecursionCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComplexityCeilingAnalyzer_FlagsBranchingRecursion_WhenCacheIsWrittenAndNeverRead()
    {
        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(WriteOnlyCacheRecursionCode,
            new DiagnosticResult("E128152", DiagnosticSeverity.Warning)
                .WithLocation(5, 5));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComplexityCeilingAnalyzer_Silent_WhenCubicLoopMatchesCubicCeiling()
    {
        return VerifyWithCeilingAsync("cubic", DepthThreeLoopCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComplexityCeilingAnalyzer_Silent_WhenInnerLoopRunsOverOuterElement()
    {
        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(CoordinateLoopCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComplexityCeilingAnalyzer_Silent_WhenIndexedLoopBoundIsOuterElement()
    {
        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(IndexedCoordinateLoopCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComplexityCeilingAnalyzer_Silent_WhenInnerLoopRunsOverForHeaderElement()
    {
        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(ForHeaderCoordinateLoopCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComplexityCeilingAnalyzer_FlagsNestedLoop_WhenInnerBoundReadsOuterCounter()
    {
        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(TriangularLoopCode,
            new DiagnosticResult("E128152", DiagnosticSeverity.Warning)
                .WithLocation(7, 13));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComplexityCeilingAnalyzer_Silent_WhenInnerLoopsRunOverFixedStaticArrays()
    {
        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(FixedStaticArrayCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComplexityCeilingAnalyzer_Silent_WhenForLoopBoundReadsFixedStaticArrayLength()
    {
        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(FixedStaticArrayForLoopCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComplexityCeilingAnalyzer_FlagsNestedLoop_WhenStaticCollectionIsMutable()
    {
        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(MutableStaticCollectionCode,
            new DiagnosticResult("E128152", DiagnosticSeverity.Warning)
                .WithLocation(11, 13));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComplexityCeilingAnalyzer_FlagsNestedLoop_WhenStaticArrayInitializerIsNotFixed()
    {
        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(ComputedStaticArrayCode,
            new DiagnosticResult("E128152", DiagnosticSeverity.Warning)
                .WithLocation(11, 13));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComplexityCeilingAnalyzer_Silent_WhenAncestorWalkClaimsEachNodeOnce()
    {
        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(ClaimedAncestorWalkCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComplexityCeilingAnalyzer_FlagsNestedLoop_WhenClaimGuardNamesAnUnrelatedSymbol()
    {
        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(UnrelatedClaimCode,
            new DiagnosticResult("E128152", DiagnosticSeverity.Warning)
                .WithLocation(23, 13));
    }
}
