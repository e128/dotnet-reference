using System;
using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BranchCoverageExtraExceptionMessageControlFlowTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<ExceptionMessageInControlFlowAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_Throws_WhenContextIsNull()
    {
        var analyzer = new ExceptionMessageInControlFlowAnalyzer();

        _ = Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenToStringHasArguments()
    {
        return VerifyAsync("""
                           using System;

                           sealed class CodeException : Exception
                           {
                               public int Code { get; set; }

                               public string ToString(int radix) => radix.ToString();
                           }

                           class C
                           {
                               bool M(CodeException ex)
                               {
                                   if (ex.ToString(10).Length > 0)
                                   {
                                       return true;
                                   }

                                   return false;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenToStringDrivesAnIfCondition()
    {
        return VerifyAsync("""
                           using System;
                           using System.Net.Http;

                           class C
                           {
                               bool M(HttpRequestException ex)
                               {
                                   if ({|E128328:ex.ToString()|}.Contains("timeout"))
                                   {
                                       return true;
                                   }

                                   return false;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenMessageDrivesWhileDoAndForConditions()
    {
        return VerifyAsync("""
                           using System.Net.Http;

                           class C
                           {
                               void WhileLoop(HttpRequestException ex)
                               {
                                   while ({|E128328:ex.Message|}.Length > 0)
                                   {
                                       break;
                                   }
                               }

                               void DoLoop(HttpRequestException ex)
                               {
                                   do
                                   {
                                       break;
                                   }
                                   while ({|E128328:ex.Message|}.Length > 0);
                               }

                               void ForLoop(HttpRequestException ex)
                               {
                                   for (; {|E128328:ex.Message|}.Length > 0;)
                                   {
                                       break;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenMessageDrivesConditionalOrSwitchExpressions()
    {
        return VerifyAsync("""
                           using System.Net.Http;

                           class C
                           {
                               int Conditional(HttpRequestException ex)
                               {
                                   return {|E128328:ex.Message|}.Length > 0 ? 1 : 0;
                               }

                               int SwitchExpression(HttpRequestException ex)
                               {
                                   return {|E128328:ex.Message|} switch
                                   {
                                       "timeout" => 1,
                                       _ => 0
                                   };
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMessageSitsInAFieldInitializer()
    {
        return VerifyAsync("""
                           using System.Net.Http;

                           class C
                           {
                               private static readonly HttpRequestException Ex = new("timeout");

                               private readonly bool _isTimeout = Ex.Message.Contains("timeout");
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMessageSitsInAnExpressionBodiedMethod()
    {
        return VerifyAsync("""
                           using System.Net.Http;

                           class C
                           {
                               bool M(HttpRequestException ex) => ex.Message.Contains("timeout");
                           }
                           """);
    }
}
