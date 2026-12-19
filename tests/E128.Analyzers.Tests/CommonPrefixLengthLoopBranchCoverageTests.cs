using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class CommonPrefixLengthLoopBranchCoverageTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<CommonPrefixLengthLoopAnalyzer>(
            "using System;\n\n" + code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Analyzer_ReportsLoop_WhenEqualityComesFirstOnStrings()
    {
        return VerifyAsync("""
                           class C
                           {
                               int M(string left, string right)
                               {
                                   var i = 0;
                                   {|E128417:while (left[i] == right[i] && i < left.Length && i < right.Length) i++;|}
                                   return i;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Analyzer_ReportsLoop_WhenPreIncrementWalksArraysWithSwappedBounds()
    {
        return VerifyAsync("""
                           class C
                           {
                               int M(char[] left, char[] right)
                               {
                                   var i = 0;
                                   {|E128417:while (i < right.Length && i < left.Length && left[i] == right[i])
                                   {
                                       ++i;
                                   }|}
                                   return i;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Analyzer_ReportsLoop_WhenAddAssignAdvancesSpans()
    {
        return VerifyAsync("""
                           class C
                           {
                               int M(Span<int> left, Span<int> right)
                               {
                                   var i = 0;
                                   {|E128417:while (i < left.Length && i < right.Length && left[i] == right[i]) i += 1;|}
                                   return i;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Analyzer_ReportsLoop_WhenSelfAdditionAdvancesArrays()
    {
        return VerifyAsync("""
                           class C
                           {
                               int M(byte[] left, byte[] right)
                               {
                                   var i = 0;
                                   {|E128417:while (i < left.Length && i < right.Length && left[i] == right[i]) i = i + 1;|}
                                   return i;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Analyzer_IsSilent_WhenConjunctCountIsNotThree()
    {
        return VerifyAsync("""
                           class C
                           {
                               int TwoConjuncts(int[] a, int[] b)
                               {
                                   var i = 0;
                                   while (i < a.Length && a[i] == b[i]) i++;
                                   return i;
                               }

                               int FourConjuncts(int[] a, int[] b, bool flag)
                               {
                                   var i = 0;
                                   while (flag && i < a.Length && i < b.Length && a[i] == b[i]) i++;
                                   return i;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Analyzer_IsSilent_WhenNoConjunctIsAnEquality()
    {
        return VerifyAsync("""
                           class C
                           {
                               int FlagConjunct(int[] a, int[] b, bool flag)
                               {
                                   var i = 0;
                                   while (i < a.Length && i < b.Length && flag) i++;
                                   return i;
                               }

                               int OnlyFlags(bool x, bool y, bool z)
                               {
                                   var i = 0;
                                   while (x && y && z) i++;
                                   return i;
                               }

                               int OnlyComparisons(int[] a, int[] b, int[] c)
                               {
                                   var i = 0;
                                   while (i < a.Length && i < b.Length && i < c.Length) i++;
                                   return i;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Analyzer_IsSilent_WhenEqualityOperandsAreNotIndexedByOneIdentifier()
    {
        return VerifyAsync("""
                           class C
                           {
                               int LeftIsNotAnElement(int[] a, int[] b)
                               {
                                   var i = 0;
                                   while (i < a.Length && i < b.Length && a.Length == b[i]) i++;
                                   return i;
                               }

                               int RightIsNotAnElement(int[] a, int[] b)
                               {
                                   var i = 0;
                                   while (i < a.Length && i < b.Length && a[i] == 3) i++;
                                   return i;
                               }

                               int IndexNamesDiffer(int[] a, int[] b)
                               {
                                   var i = 0;
                                   var j = 0;
                                   while (i < a.Length && i < b.Length && a[i] == b[j]) i++;
                                   return i + j;
                               }

                               int IndexIsLiteral(int[] a, int[] b)
                               {
                                   var i = 0;
                                   while (i < a.Length && i < b.Length && a[0] == b[0]) i++;
                                   return i;
                               }

                               int IndexIsExpression(int[] a, int[] b)
                               {
                                   var i = 0;
                                   while (i < a.Length && i < b.Length && a[i + 0] == b[i + 0]) i++;
                                   return i;
                               }

                               int ElementHasTwoIndexes(int[,] m, int[,] n)
                               {
                                   var i = 0;
                                   while (i < m.Length && i < n.Length && m[i, 0] == n[i, 0]) i++;
                                   return i;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Analyzer_IsSilent_WhenBoundsDoNotCoverBothSequences()
    {
        return VerifyAsync("""
                           class C
                           {
                               int LeftBoundRepeated(int[] a, int[] b)
                               {
                                   var i = 0;
                                   while (i < a.Length && i < a.Length && a[i] == b[i]) i++;
                                   return i;
                               }

                               int RightBoundRepeated(int[] a, int[] b)
                               {
                                   var i = 0;
                                   while (i < b.Length && i < b.Length && a[i] == b[i]) i++;
                                   return i;
                               }

                               int BoundUsesAnotherIndex(int[] a, int[] b)
                               {
                                   var i = 0;
                                   var j = 0;
                                   while (j < a.Length && j < b.Length && a[i] == b[i]) i++;
                                   return i + j;
                               }

                               int BoundStartsWithLiteral(int[] a, int[] b)
                               {
                                   var i = 0;
                                   while (0 < a.Length && i < b.Length && a[i] == b[i]) i++;
                                   return i;
                               }

                               int BoundEndsWithoutMemberAccess(int[] a, int[] b, int n)
                               {
                                   var i = 0;
                                   while (i < n && i < b.Length && a[i] == b[i]) i++;
                                   return i;
                               }

                               int BoundEndsWithAnotherMember(int[] a, int[] b)
                               {
                                   var i = 0;
                                   while (i < a.Rank && i < b.Length && a[i] == b[i]) i++;
                                   return i;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Analyzer_IsSilent_WhenBodyDecrementsOrScalesTheIndex()
    {
        return VerifyAsync("""
                           class C
                           {
                               int PostDecrement(int[] a, int[] b)
                               {
                                   var i = 0;
                                   while (i < a.Length && i < b.Length && a[i] == b[i]) i--;
                                   return i;
                               }

                               int PreDecrement(int[] a, int[] b)
                               {
                                   var i = 0;
                                   while (i < a.Length && i < b.Length && a[i] == b[i]) --i;
                                   return i;
                               }

                               int SubtractAssign(int[] a, int[] b)
                               {
                                   var i = 0;
                                   while (i < a.Length && i < b.Length && a[i] == b[i]) i -= 1;
                                   return i;
                               }

                               int MultiplyAssign(int[] a, int[] b)
                               {
                                   var i = 0;
                                   while (i < a.Length && i < b.Length && a[i] == b[i]) i *= 2;
                                   return i;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Analyzer_IsSilent_WhenAddAssignIsNotAStepOfOneOnTheIndex()
    {
        return VerifyAsync("""
                           class C
                           {
                               int StepOfTwo(int[] a, int[] b)
                               {
                                   var i = 0;
                                   while (i < a.Length && i < b.Length && a[i] == b[i]) i += 2;
                                   return i;
                               }

                               int StepFromVariable(int[] a, int[] b, int step)
                               {
                                   var i = 0;
                                   while (i < a.Length && i < b.Length && a[i] == b[i]) i += step;
                                   return i;
                               }

                               int StepFromCharLiteral(int[] a, int[] b)
                               {
                                   var i = 0;
                                   while (i < a.Length && i < b.Length && a[i] == b[i]) i += '1';
                                   return i;
                               }

                               int AnotherIndexAdvances(int[] a, int[] b)
                               {
                                   var i = 0;
                                   var j = 0;
                                   while (i < a.Length && i < b.Length && a[i] == b[i]) j += 1;
                                   return i + j;
                               }

                               int ElementAdvances(int[] a, int[] b)
                               {
                                   var i = 0;
                                   while (i < a.Length && i < b.Length && a[i] == b[i]) a[0] += 1;
                                   return i;
                               }

                               int ElementPostIncrements(int[] a, int[] b)
                               {
                                   var i = 0;
                                   while (i < a.Length && i < b.Length && a[i] == b[i]) a[0]++;
                                   return i;
                               }

                               int ElementPreIncrements(int[] a, int[] b)
                               {
                                   var i = 0;
                                   while (i < a.Length && i < b.Length && a[i] == b[i]) ++a[0];
                                   return i;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Analyzer_IsSilent_WhenSimpleAssignmentIsNotSelfAdditionOfOne()
    {
        return VerifyAsync("""
                           class C
                           {
                               int AddsTwo(int[] a, int[] b)
                               {
                                   var i = 0;
                                   while (i < a.Length && i < b.Length && a[i] == b[i]) i = i + 2;
                                   return i;
                               }

                               int Subtracts(int[] a, int[] b)
                               {
                                   var i = 0;
                                   while (i < a.Length && i < b.Length && a[i] == b[i]) i = i - 1;
                                   return i;
                               }

                               int AssignsConstant(int[] a, int[] b)
                               {
                                   var i = 0;
                                   while (i < a.Length && i < b.Length && a[i] == b[i]) i = 5;
                                   return i;
                               }

                               int AddsToAnotherIndex(int[] a, int[] b)
                               {
                                   var i = 0;
                                   var j = 0;
                                   while (i < a.Length && i < b.Length && a[i] == b[i]) i = j + 1;
                                   return i + j;
                               }

                               int AssignsAnotherIndex(int[] a, int[] b)
                               {
                                   var i = 0;
                                   var j = 0;
                                   while (i < a.Length && i < b.Length && a[i] == b[i]) j = i + 1;
                                   return i + j;
                               }

                               int AssignsElement(int[] a, int[] b)
                               {
                                   var i = 0;
                                   while (i < a.Length && i < b.Length && a[i] == b[i]) a[0] = i + 1;
                                   return i;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Analyzer_IsSilent_WhenBodyIsNotASingleIncrementStatement()
    {
        return VerifyAsync("""
                           class C
                           {
                               void Touch()
                               {
                               }

                               int CallsMethod(int[] a, int[] b)
                               {
                                   var i = 0;
                                   while (i < a.Length && i < b.Length && a[i] == b[i]) Touch();
                                   return i;
                               }

                               int TwoStatements(int[] a, int[] b)
                               {
                                   var i = 0;
                                   while (i < a.Length && i < b.Length && a[i] == b[i])
                                   {
                                       i++;
                                       i++;
                                   }

                                   return i;
                               }

                               int EmptyBlock(int[] a, int[] b)
                               {
                                   var i = 0;
                                   while (i < a.Length && i < b.Length && a[i] == b[i])
                                   {
                                   }

                                   return i;
                               }

                               int EmptyStatement(int[] a, int[] b)
                               {
                                   var i = 0;
                                   while (i < a.Length && i < b.Length && a[i] == b[i]) ;
                                   return i;
                               }

                               int NestedIf(int[] a, int[] b)
                               {
                                   var i = 0;
                                   while (i < a.Length && i < b.Length && a[i] == b[i]) if (i > 4) i++;
                                   return i;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Analyzer_IsSilent_WhenIndexIsAParameterOrField()
    {
        return VerifyAsync("""
                           class C
                           {
                               int _i;

                               int ParameterIndex(int[] a, int[] b, int i)
                               {
                                   while (i < a.Length && i < b.Length && a[i] == b[i]) i++;
                                   return i;
                               }

                               int FieldIndex(int[] a, int[] b)
                               {
                                   while (_i < a.Length && _i < b.Length && a[_i] == b[_i]) _i++;
                                   return _i;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Analyzer_IsSilent_WhenAnOperandTypeIsNotSliceable()
    {
        return VerifyAsync("""
                           sealed class Box
                           {
                               public int Length => 0;

                               public char this[int index] => 'a';
                           }

                           class C
                           {
                               int RightIsBox(string left, Box right)
                               {
                                   var i = 0;
                                   while (i < left.Length && i < right.Length && left[i] == right[i]) i++;
                                   return i;
                               }

                               int LeftIsBox(Box left, string right)
                               {
                                   var i = 0;
                                   while (i < left.Length && i < right.Length && left[i] == right[i]) i++;
                                   return i;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fixer_DeclinesLoop_WhenCompilationLacksCommonPrefixLength()
    {
        return CodeFixTestRunner.NoFixAsync<CommonPrefixLengthLoopAnalyzer, CommonPrefixLengthLoopCodeFixProvider>(
            """
            class C
            {
                int M(string left, string right)
                {
                    var i = 0;
                    {|E128417:while (i < left.Length && i < right.Length && left[i] == right[i]) i++;|}
                    return i;
                }
            }
            """,
            references: ReferenceAssemblies.NetStandard.NetStandard20);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fixer_ReplacesLoop_WhenAddAssignAdvancesReadOnlySpans()
    {
        return CodeFixTestRunner.RunAsync<CommonPrefixLengthLoopAnalyzer, CommonPrefixLengthLoopCodeFixProvider>(
            """
            using System;

            class C
            {
                int M(ReadOnlySpan<int> left, ReadOnlySpan<int> right)
                {
                    var i = 0;
                    {|E128417:while (i < right.Length && i < left.Length && left[i] == right[i])
                    {
                        i += 1;
                    }|}
                    return i;
                }
            }
            """,
            """
            using System;

            class C
            {
                int M(ReadOnlySpan<int> left, ReadOnlySpan<int> right)
                {
                    var i = 0;
                    i = MemoryExtensions.CommonPrefixLength(left, right);
                    return i;
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }
}
