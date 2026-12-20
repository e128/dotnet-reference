using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ManualSpanSumAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<ManualSpanSumAnalyzer>("using System;\n\n" + TestStubs.TensorPrimitives + "\n\n" + code);
    }

    private static Task VerifyWithoutStubAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<ManualSpanSumAnalyzer>(code);
    }

    private const string GenericReductionTensorPrimitives =
        """
        namespace System.Numerics.Tensors
        {
            public static class TensorPrimitives
            {
                public static T Sum<T>(ReadOnlySpan<T> values)
                {
                    return default;
                }

                public static T Max<T>(ReadOnlySpan<T> values)
                {
                    return default;
                }

                public static T Average<T>(ReadOnlySpan<T> values)
                {
                    return default;
                }
            }
        }
        """;

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenALoopSumsAFloatArray()
    {
        return VerifyAsync("""
                           class C
                           {
                               float Sum(float[] values)
                               {
                                   float sum = 0;
                                   {|E128135:foreach (var value in values)
                                   {
                                       sum += value;
                                   }|}
                                   return sum;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenALoopSumsADoubleSpan()
    {
        return VerifyAsync("""
                           class C
                           {
                               double Sum(ReadOnlySpan<double> values)
                               {
                                   double sum = 0;
                                   {|E128135:foreach (var value in values)
                                   {
                                       sum += value;
                                   }|}
                                   return sum;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheTensorTypeIsMissing()
    {
        return VerifyWithoutStubAsync("""
                                      class C
                                      {
                                          float Sum(float[] values)
                                          {
                                              float sum = 0;
                                              foreach (var value in values)
                                              {
                                                  sum += value;
                                              }
                                              return sum;
                                          }
                                      }
                                      """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheElementTypeIsInt()
    {
        return VerifyAsync("""
                           class C
                           {
                               int Sum(int[] values)
                               {
                                   int sum = 0;
                                   foreach (var value in values)
                                   {
                                       sum += value;
                                   }
                                   return sum;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBodyDoesMoreThanAdd()
    {
        return VerifyAsync("""
                           class C
                           {
                               float Sum(float[] values)
                               {
                                   float sum = 0;
                                   foreach (var value in values)
                                   {
                                       sum += value;
                                       sum *= 2;
                                   }
                                   return sum;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheSumIsADoubleAndTheSourceIsFloat()
    {
        return VerifyAsync("""
                           class C
                           {
                               double Sum(float[] values)
                               {
                                   double sum = 0;
                                   foreach (var value in values)
                                   {
                                       sum += value;
                                   }
                                   return sum;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenALoopComputesTheMaximum()
    {
        return VerifyAsync("""
                           class C
                           {
                               double Max(double[] values)
                               {
                                   double max = double.MinValue;
                                   {|E128135:foreach (var value in values)
                                   {
                                       if (value > max)
                                       {
                                           max = value;
                                       }
                                   }|}
                                   return max;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenALoopComputesTheMinimum()
    {
        return VerifyAsync("""
                           class C
                           {
                               float Min(float[] values)
                               {
                                   float min = float.MaxValue;
                                   {|E128135:foreach (var value in values)
                                   {
                                       if (value < min)
                                       {
                                           min = value;
                                       }
                                   }|}
                                   return min;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheMaximumStartsAtAnArbitraryValue()
    {
        return VerifyAsync("""
                           class C
                           {
                               double Max(double[] values)
                               {
                                   double max = 0;
                                   foreach (var value in values)
                                   {
                                       if (value > max)
                                       {
                                           max = value;
                                       }
                                   }
                                   return max;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheMaximumConditionUsesCompoundAssignment()
    {
        return VerifyAsync("""
                           class C
                           {
                               double Max(double[] values)
                               {
                                   double max = double.MinValue;
                                   foreach (var value in values)
                                   {
                                       if (value > max)
                                       {
                                           max += value;
                                       }
                                   }
                                   return max;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheMinimumStartsAtZero()
    {
        return VerifyAsync("""
                           class C
                           {
                               double Min(double[] values)
                               {
                                   double min = 0;
                                   foreach (var value in values)
                                   {
                                       if (value < min)
                                       {
                                           min = value;
                                       }
                                   }
                                   return min;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheAccumulatorIsWrittenBeforeTheLoop()
    {
        return VerifyAsync("""
                           class C
                           {
                               double Max(double[] values)
                               {
                                   double max = double.MinValue;
                                   max = 0;
                                   foreach (var value in values)
                                   {
                                       if (value > max)
                                       {
                                           max = value;
                                       }
                                   }
                                   return max;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheAccumulatorIsReadBeforeTheLoop()
    {
        return VerifyAsync("""
                           class C
                           {
                               double Max(double[] values)
                               {
                                   double max = double.MinValue;
                                   Console.WriteLine(max);
                                   foreach (var value in values)
                                   {
                                       if (value > max)
                                       {
                                           max = value;
                                       }
                                   }
                                   return max;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ManualSpanSumAnalyzer_WidenedPrimitives_ReportOrRefuse()
    {
        return VerifyAsync("""
                           class C
                           {
                               float Average(float[] values)
                               {
                                   float avg = 0;
                                   {|E128135:foreach (var value in values)
                                   {
                                       avg += value / values.Length;
                                   }|}
                                   return avg;
                               }

                               double StdDev(double[] values, double mean)
                               {
                                   double squares = 0;
                                   foreach (var value in values)
                                   {
                                       squares += (value - mean) * (value - mean);
                                   }
                                   return Math.Sqrt(squares / values.Length);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ManualSpanSumAnalyzer_MatchesGenericReduction_WhenOnlyGenericOverloadsDeclared()
    {
        return AnalyzerTestRunner.VerifyAsync<ManualSpanSumAnalyzer>(
            "using System;\n\n" + GenericReductionTensorPrimitives + "\n\n" + """
            class C
            {
                double Max(double[] values)
                {
                    double max = double.MinValue;
                    {|E128135:foreach (var value in values)
                    {
                        if (value > max)
                        {
                            max = value;
                        }
                    }|}
                    return max;
                }

                float Average(float[] values)
                {
                    float avg = 0;
                    {|E128135:foreach (var value in values)
                    {
                        avg += value / values.Length;
                    }|}
                    return avg;
                }
            }
            """);
    }
}
