using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ReturnTypeIndicatesDisposalAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<ReturnTypeIndicatesDisposalAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenObjectReturnReturnsFileFactory()
    {
        return VerifyAsync("""
                           class C
                           {
                               public object M()
                               {
                                   return {|E128353:System.IO.File.OpenRead(string.Empty)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenDynamicReturnCreatesDisposable()
    {
        return VerifyAsync("""
                           class C
                           {
                               public dynamic M()
                               {
                                   return {|E128353:new System.IO.MemoryStream()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLambdaReturnTypeIsObject()
    {
        return VerifyAsync("""
                           internal static class C
                           {
                               internal static System.Func<object> M()
                               {
                                   System.Func<object> f = () => {|E128353:System.IO.File.OpenRead(string.Empty)|};
                                   return f;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenPropertyReturnsCreationAsObject()
    {
        return VerifyAsync("""
                           class C
                           {
                               public object P => {|E128353:new System.IO.MemoryStream()|};
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenReturnTypeIsDisposable()
    {
        return VerifyAsync("""
                           class C
                           {
                               public System.IO.Stream M()
                               {
                                   return System.IO.File.OpenRead(string.Empty);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenOverrideReturnsObject()
    {
        return VerifyAsync("""
                           abstract class Base
                           {
                               public abstract object Create();
                           }

                           class Derived : Base
                           {
                               public override object Create()
                               {
                                   return new System.IO.MemoryStream();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLocalFunctionReturnsObject()
    {
        return VerifyAsync("""
                           class C
                           {
                               public object M()
                               {
                                   return Create();

                                   static object Create()
                                   {
                                       return new System.IO.MemoryStream();
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenInterfacePropertyImplementationReturnsObject()
    {
        return VerifyAsync("""
                           interface IFactory
                           {
                               object Value { get; }
                           }

                           class Derived : IFactory
                           {
                               public object Value => new System.IO.MemoryStream();
                           }
                           """);
    }
}
