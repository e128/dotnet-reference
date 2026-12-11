using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ExceptionMessageInControlFlowAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnIfConditionReadsTheMessage()
    {
        return AnalyzerTestRunner.VerifyAsync<ExceptionMessageInControlFlowAnalyzer>("""
                           using System;
                           using System.Net.Http;

                           class C
                           {
                               bool M(HttpRequestException ex)
                               {
                                   if ({|E128328:ex.Message|}.Contains("timeout"))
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
    public Task Reports_WhenASwitchReadsTheMessage()
    {
        return AnalyzerTestRunner.VerifyAsync<ExceptionMessageInControlFlowAnalyzer>("""
                           using System;
                           using System.Net.Http;

                           class C
                           {
                               int M(HttpRequestException ex)
                               {
                                   switch ({|E128328:ex.Message|})
                                   {
                                       case "timeout":
                                           return 1;
                                       default:
                                           return 0;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenACatchFilterReadsTheMessage()
    {
        return AnalyzerTestRunner.VerifyAsync<ExceptionMessageInControlFlowAnalyzer>("""
                           using System;
                           using System.Net.Http;

                           class C
                           {
                               void M()
                               {
                                   try
                                   {
                                   }
                                   catch (HttpRequestException ex) when ({|E128328:ex.Message|} == "timeout")
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheExceptionTypeExposesNoDataMembers()
    {
        return AnalyzerTestRunner.VerifyAsync<ExceptionMessageInControlFlowAnalyzer>("""
                           using System;

                           sealed class StaleCacheException : Exception
                           {
                               public StaleCacheException(string message)
                                   : base(message)
                               {
                               }
                           }

                           class C
                           {
                               bool M(StaleCacheException ex)
                               {
                                   if (ex.Message.Contains("timeout"))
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
    public Task Silent_WhenTheBaseExceptionMessageDrivesControlFlow()
    {
        return AnalyzerTestRunner.VerifyAsync<ExceptionMessageInControlFlowAnalyzer>("""
                           using System;

                           class C
                           {
                               void M()
                               {
                                   try
                                   {
                                   }
                                   catch (Exception ex) when (ex.Message == "timeout")
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheMessageIsLogged()
    {
        return AnalyzerTestRunner.VerifyAsync<ExceptionMessageInControlFlowAnalyzer>("""
                           using System;

                           class C
                           {
                               void M(Exception ex)
                               {
                                   Console.WriteLine(ex.Message);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheMessageBelongsToANonexceptionType()
    {
        return AnalyzerTestRunner.VerifyAsync<ExceptionMessageInControlFlowAnalyzer>("""
                           using System;

                           sealed class Response
                           {
                               public string Message { get; } = string.Empty;
                           }

                           class C
                           {
                               bool M(Response response)
                               {
                                   return response.Message.Contains("ok");
                               }
                           }
                           """);
    }
}
