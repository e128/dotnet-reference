using System;
using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ReturnTypeIndicatesDisposalBranchCoverageTests
{
    private const string ImplicitInterfaceSource = """
                                                   interface IMaker
                                                   {
                                                       int Count { get; }

                                                       event System.Action Changed;

                                                       object Make();
                                                   }

                                                   class C : IMaker
                                                   {
                                                       public int Count => 0;

                                                       public event System.Action Changed { add { } remove { } }

                                                       public object Make()
                                                       {
                                                           return new System.IO.MemoryStream();
                                                       }
                                                   }
                                                   """;

    private const string UnrelatedInterfaceSource = """
                                                    class C : System.IDisposable
                                                    {
                                                        public void Dispose()
                                                        {
                                                        }

                                                        public object Make()
                                                        {
                                                            return {|E128353:new System.IO.MemoryStream()|};
                                                        }
                                                    }
                                                    """;

    private const string NonFactorySource = """
                                            class C
                                            {
                                                public object Handle()
                                                {
                                                    return System.IO.File.OpenHandle("x");
                                                }

                                                public object Helper()
                                                {
                                                    return Make();
                                                }

                                                private static System.IO.Stream Make() => throw null;
                                            }
                                            """;

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<ReturnTypeIndicatesDisposalAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenExplicitCastReturnsCreatedDisposableAsObject()
    {
        return VerifyAsync("""
                           class C
                           {
                               public object M()
                               {
                                   return {|E128353:(object)new System.IO.MemoryStream()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenParenthesizedCreationIsReturnedAsObject()
    {
        return VerifyAsync("""
                           class C
                           {
                               public object M()
                               {
                                   return ({|E128353:new System.IO.MemoryStream()|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenOperatorReturnsObject()
    {
        return VerifyAsync("""
                           class C
                           {
                               public static object operator +(C left, C right)
                               {
                                   return new System.IO.MemoryStream();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAsyncMethodReturnsTaskOfObject()
    {
        return VerifyAsync("""
                           class C
                           {
                               public async System.Threading.Tasks.Task<object> M()
                               {
                                   await System.Threading.Tasks.Task.Yield();
                                   return new System.IO.MemoryStream();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMethodImplementsInterfaceImplicitly()
    {
        return VerifyAsync(ImplicitInterfaceSource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenInterfaceMembersDoNotMatchTheMethod()
    {
        return VerifyAsync(UnrelatedInterfaceSource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenInvocationIsNotAFileFactory()
    {
        return VerifyAsync(NonFactorySource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_RejectsNullContext()
    {
        _ = Assert.Throws<ArgumentNullException>(static () => new ReturnTypeIndicatesDisposalAnalyzer().Initialize(null!));
    }
}
