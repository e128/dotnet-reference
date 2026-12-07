using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class GuardPredicateReturnsTrueAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheGuardReturnsTrueFromCatch()
    {
        return AnalyzerTestRunner.VerifyAsync<GuardPredicateReturnsTrueAnalyzer>("""
                           using System;

                           class C
                           {
                               bool IsAllowed()
                               {
                                   try
                                   {
                                       return Check();
                                   }
                                   catch (InvalidOperationException)
                                   {
                                       return {|E128292:true|};
                                   }
                               }

                               static bool Check() => true;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenALocalFunctionGuardReturnsTrueFromCatch()
    {
        return AnalyzerTestRunner.VerifyAsync<GuardPredicateReturnsTrueAnalyzer>("""
                           using System;

                           class C
                           {
                               void M()
                               {
                                   bool HasAccess()
                                   {
                                       try
                                       {
                                           return true;
                                       }
                                       catch (Exception)
                                       {
                                           return {|E128292:true|};
                                       }
                                   }

                                   _ = HasAccess();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThePropertyGuardReturnsTrueFromCatch()
    {
        return AnalyzerTestRunner.VerifyAsync<GuardPredicateReturnsTrueAnalyzer>("""
                           using System;

                           class C
                           {
                               static bool Check() => true;

                               bool CanEnter
                               {
                                   get
                                   {
                                       try
                                       {
                                           return Check();
                                       }
                                       catch (Exception)
                                       {
                                           return {|E128292:true|};
                                       }
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheGuardReturnsFalseFromCatch()
    {
        return AnalyzerTestRunner.VerifyAsync<GuardPredicateReturnsTrueAnalyzer>("""
                           using System;

                           class C
                           {
                               bool IsAllowed()
                               {
                                   try
                                   {
                                       return Check();
                                   }
                                   catch (Exception)
                                   {
                                       return false;
                                   }
                               }

                               static bool Check() => true;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheMethodIsNotAGuardName()
    {
        return AnalyzerTestRunner.VerifyAsync<GuardPredicateReturnsTrueAnalyzer>("""
                           using System;

                           class C
                           {
                               bool Compute()
                               {
                                   try
                                   {
                                       return Check();
                                   }
                                   catch (Exception)
                                   {
                                       return true;
                                   }
                               }

                               static bool Check() => true;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCatchRethrows()
    {
        return AnalyzerTestRunner.VerifyAsync<GuardPredicateReturnsTrueAnalyzer>("""
                           using System;

                           class C
                           {
                               bool IsAllowed()
                               {
                                   try
                                   {
                                       return Check();
                                   }
                                   catch (Exception)
                                   {
                                       throw;
                                   }
                               }

                               static bool Check() => true;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheTrueReturnBelongsToANestedLambda()
    {
        return AnalyzerTestRunner.VerifyAsync<GuardPredicateReturnsTrueAnalyzer>("""
                           using System;

                           class C
                           {
                               bool IsAllowed()
                               {
                                   try
                                   {
                                       return Check();
                                   }
                                   catch (Exception)
                                   {
                                       Func<bool> fallback = () => true;
                                       return fallback();
                                   }
                               }

                               static bool Check() => true;
                           }
                           """);
    }
}
