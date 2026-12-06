using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class EventArgsEmptyAllocationAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheParameterlessConstructorIsUsed()
    {
        return AnalyzerTestRunner.VerifyAsync<EventArgsEmptyAllocationAnalyzer>("""
                           using System;

                           class C
                           {
                               void M()
                               {
                                   _ = {|E128276:new EventArgs()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheQualifiedConstructorIsUsed()
    {
        return AnalyzerTestRunner.VerifyAsync<EventArgsEmptyAllocationAnalyzer>("""
                           class C
                           {
                               void M()
                               {
                                   _ = {|E128276:new System.EventArgs()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheTargetTypedConstructorIsUsed()
    {
        return AnalyzerTestRunner.VerifyAsync<EventArgsEmptyAllocationAnalyzer>("""
                           using System;

                           class C
                           {
                               EventArgs M()
                               {
                                   return {|E128276:new()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheTypeIsDerived()
    {
        return AnalyzerTestRunner.VerifyAsync<EventArgsEmptyAllocationAnalyzer>("""
                           using System;

                           sealed class CustomEventArgs : EventArgs
                           {
                           }

                           class C
                           {
                               void M()
                               {
                                   _ = new CustomEventArgs();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCreationCarriesAnInitializer()
    {
        return AnalyzerTestRunner.VerifyAsync<EventArgsEmptyAllocationAnalyzer>("""
                           using System;

                           class C
                           {
                               void M()
                               {
                                   _ = new EventArgs { };
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenATypeAliasNamesTheType()
    {
        return AnalyzerTestRunner.VerifyAsync<EventArgsEmptyAllocationAnalyzer>("""
                           using E = System.EventArgs;

                           class C
                           {
                               void M()
                               {
                                   _ = new E();
                               }
                           }
                           """);
    }
}
