using System.Threading.Tasks;
using E128.Analyzers.Style;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class UnderscoreVariableAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_LocalDeclarationNamedUnderscore()
    {
        return AnalyzerTestRunner.VerifyAsync<UnderscoreVariableAnalyzer>("""
                           class C
                           {
                               int M()
                               {
                                   var {|E128374:_|} = 42;
                                   return _;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForeachVariableNamedUnderscore()
    {
        return AnalyzerTestRunner.VerifyAsync<UnderscoreVariableAnalyzer>("""
                           using System.Collections.Generic;
                           class C
                           {
                               int M(List<int> items)
                               {
                                   var count = 0;
                                   foreach (var {|E128374:_|} in items)
                                   {
                                       count++;
                                   }

                                   return count;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_CatchDeclarationNamedUnderscore()
    {
        return AnalyzerTestRunner.VerifyAsync<UnderscoreVariableAnalyzer>("""
                           using System;
                           class C
                           {
                               void M()
                               {
                                   try
                                   {
                                       Console.WriteLine();
                                   }
                                   catch (Exception {|E128374:_|})
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_VerbatimUnderscorePatternVariable()
    {
        return AnalyzerTestRunner.VerifyAsync<UnderscoreVariableAnalyzer>("""
                           class C
                           {
                               bool M(object value)
                               {
                                   return value is int {|E128374:@_|} && @_ > 0;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_DiscardAssignment()
    {
        return AnalyzerTestRunner.VerifyAsync<UnderscoreVariableAnalyzer>("""
                           class C
                           {
                               int Compute() => 1;

                               void M()
                               {
                                   _ = Compute();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_OutDiscardAndPatternDiscard()
    {
        return AnalyzerTestRunner.VerifyAsync<UnderscoreVariableAnalyzer>("""
                           class C
                           {
                               bool M(string text, object value)
                               {
                                   return int.TryParse(text, out _) && value is string _ && int.TryParse(text, out var _);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_LambdaParameterNamedUnderscore()
    {
        return AnalyzerTestRunner.VerifyAsync<UnderscoreVariableAnalyzer>("""
                           using System;
                           class C
                           {
                               Func<int, int> M()
                               {
                                   return _ => 1;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_VariableNamedUnderscorePrefix()
    {
        return AnalyzerTestRunner.VerifyAsync<UnderscoreVariableAnalyzer>("""
                           class C
                           {
                               int M()
                               {
                                   var _x = 42;
                                   return _x;
                               }
                           }
                           """);
    }
}
