using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class SearchResultIndexGuardAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenARangeReadsAnUnguardedSearchResult()
    {
        return AnalyzerTestRunner.VerifyAsync<SearchResultIndexGuardAnalyzer>("""
                                                                              using System;

                                                                              class C
                                                                              {
                                                                                  string M(string text, string marker)
                                                                                  {
                                                                                      var index = text.IndexOf(marker, StringComparison.Ordinal);
                                                                                      return text[{|E128327:index..|}];
                                                                                  }
                                                                              }
                                                                              """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnElementAccessReadsAnUnguardedSearchResult()
    {
        return AnalyzerTestRunner.VerifyAsync<SearchResultIndexGuardAnalyzer>("""
                                                                              class C
                                                                              {
                                                                                  char M(string text)
                                                                                  {
                                                                                      var index = text.IndexOf('x');
                                                                                      return {|E128327:text[index]|};
                                                                                  }
                                                                              }
                                                                              """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheResultIsGuardedByALengthComparison()
    {
        return AnalyzerTestRunner.VerifyAsync<SearchResultIndexGuardAnalyzer>("""
                                                                              class C
                                                                              {
                                                                                  string M(string text, string marker)
                                                                                  {
                                                                                      var index = text.IndexOf(marker);
                                                                                      if (index < 0)
                                                                                      {
                                                                                          return string.Empty;
                                                                                      }

                                                                                      return text[index..];
                                                                                  }
                                                                              }
                                                                              """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheResultIsGuardedByAMissComparison()
    {
        return AnalyzerTestRunner.VerifyAsync<SearchResultIndexGuardAnalyzer>("""
                                                                              class C
                                                                              {
                                                                                  string M(string text, string marker)
                                                                                  {
                                                                                      var index = text.IndexOf(marker);
                                                                                      if (index != -1)
                                                                                      {
                                                                                          return text[index..];
                                                                                      }

                                                                                      return string.Empty;
                                                                                  }
                                                                              }
                                                                              """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAPositiveLengthComparisonExcludesTheMissValue()
    {
        return AnalyzerTestRunner.VerifyAsync<SearchResultIndexGuardAnalyzer>("""
                                                                              class C
                                                                              {
                                                                                  string M(string text)
                                                                                  {
                                                                                      var end = text.IndexOf('>');
                                                                                      if (end > "<Version>".Length)
                                                                                      {
                                                                                          return text["<Version>".Length..end];
                                                                                      }

                                                                                      return string.Empty;
                                                                                  }
                                                                              }
                                                                              """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheResultSitsOnTheRightOfTheComparison()
    {
        return AnalyzerTestRunner.VerifyAsync<SearchResultIndexGuardAnalyzer>("""
                                                                              class C
                                                                              {
                                                                                  char M(string text)
                                                                                  {
                                                                                      var index = text.IndexOf('x');
                                                                                      if (0 <= index)
                                                                                      {
                                                                                          return text[index];
                                                                                      }

                                                                                      return default;
                                                                                  }
                                                                              }
                                                                              """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheComparisonAdmitsTheMissValue()
    {
        return AnalyzerTestRunner.VerifyAsync<SearchResultIndexGuardAnalyzer>("""
                                                                              class C
                                                                              {
                                                                                  char M(string text)
                                                                                  {
                                                                                      var index = text.IndexOf('x');
                                                                                      if (index < 5)
                                                                                      {
                                                                                          return {|E128327:text[index]|};
                                                                                      }

                                                                                      return default;
                                                                                  }
                                                                              }
                                                                              """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheResultIsNotUsedAsAnIndex()
    {
        return AnalyzerTestRunner.VerifyAsync<SearchResultIndexGuardAnalyzer>("""
                                                                              class C
                                                                              {
                                                                                  int M(string text, string marker)
                                                                                  {
                                                                                      var index = text.IndexOf(marker);
                                                                                      return index;
                                                                                  }
                                                                              }
                                                                              """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheSliceArgumentIsNotASearchResult()
    {
        return AnalyzerTestRunner.VerifyAsync<SearchResultIndexGuardAnalyzer>("""
                                                                              class C
                                                                              {
                                                                                  string M(string text)
                                                                                  {
                                                                                      var count = text.Length - 1;
                                                                                      return text.Substring(count);
                                                                                  }
                                                                              }
                                                                              """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAConstantPatternGuardsTheResult()
    {
        return AnalyzerTestRunner.VerifyAsync<SearchResultIndexGuardAnalyzer>("""
                                                                              class C
                                                                              {
                                                                                  string M(string text, string marker)
                                                                                  {
                                                                                      var index = text.IndexOf(marker);
                                                                                      if (index is -1)
                                                                                      {
                                                                                          return string.Empty;
                                                                                      }

                                                                                      return text[index..];
                                                                                  }
                                                                              }
                                                                              """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenARelationalPatternGuardsTheResult()
    {
        return AnalyzerTestRunner.VerifyAsync<SearchResultIndexGuardAnalyzer>("""
                                                                              class C
                                                                              {
                                                                                  string M(string text, string marker)
                                                                                  {
                                                                                      var index = text.IndexOf(marker);
                                                                                      if (index is > 0)
                                                                                      {
                                                                                          return text[index..];
                                                                                      }

                                                                                      return string.Empty;
                                                                                  }
                                                                              }
                                                                              """);
    }
}
