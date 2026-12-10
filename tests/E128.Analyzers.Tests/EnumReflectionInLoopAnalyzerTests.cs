using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class EnumReflectionInLoopAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenValuesIsReadInsideALoop()
    {
        return AnalyzerTestRunner.VerifyAsync<EnumReflectionInLoopAnalyzer>("""
                           using System;

                           enum Mode
                           {
                               None,
                               Fast
                           }

                           class C
                           {
                               void M()
                               {
                                   foreach (var item in new[] { 1, 2 })
                                   {
                                       _ = {|E128339:Enum.GetValues<Mode>()|};
                                       _ = item;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenNameIsReadInsideAForLoop()
    {
        return AnalyzerTestRunner.VerifyAsync<EnumReflectionInLoopAnalyzer>("""
                           using System;

                           enum Mode
                           {
                               None,
                               Fast
                           }

                           class C
                           {
                               void M()
                               {
                                   for (var index = 0; index < 2; index++)
                                   {
                                       _ = {|E128339:Enum.GetName(typeof(Mode), index)|};
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCallRunsOnce()
    {
        return AnalyzerTestRunner.VerifyAsync<EnumReflectionInLoopAnalyzer>("""
                           using System;

                           enum Mode
                           {
                               None,
                               Fast
                           }

                           class C
                           {
                               Array M()
                               {
                                   return Enum.GetValues<Mode>();
                               }
                           }
                           """);
    }
}
