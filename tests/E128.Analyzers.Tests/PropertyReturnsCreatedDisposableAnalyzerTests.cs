using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class PropertyReturnsCreatedDisposableAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<PropertyReturnsCreatedDisposableAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenGetAccessorReturnsFileFactory()
    {
        return VerifyAsync("""
                           class Example
                           {
                               public System.IO.Stream P
                               {
                                   get { return {|E128352:System.IO.File.OpenRead(string.Empty)|}; }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenExpressionBodiedPropertyCreatesDisposable()
    {
        return VerifyAsync("""
                           class Example
                           {
                               public System.IO.MemoryStream P => {|E128352:new System.IO.MemoryStream()|};
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenEveryReturnCreatesDisposable()
    {
        return VerifyAsync("""
                           class Example
                           {
                               private readonly bool _memory;

                               public object P
                               {
                                   get
                                   {
                                       if (_memory)
                                       {
                                           return {|E128352:new System.IO.MemoryStream()|};
                                       }

                                       return {|E128352:System.IO.File.OpenRead(string.Empty)|};
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenGetterReturnsStoredValue()
    {
        return VerifyAsync("""
                           class Example
                           {
                               private readonly System.IDisposable _value = new System.IO.MemoryStream();

                               public System.IDisposable Value => _value;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenOneReturnReturnsStoredValue()
    {
        return VerifyAsync("""
                           class Example
                           {
                               private System.IO.Stream _cache = System.IO.Stream.Null;

                               public System.IO.Stream Mixed
                               {
                                   get
                                   {
                                       if (_cache.CanRead)
                                       {
                                           return _cache;
                                       }

                                       return new System.IO.MemoryStream();
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenPropertyIsStatic()
    {
        return VerifyAsync("""
                           class Example
                           {
                               public static System.IO.Stream Shared => new System.IO.MemoryStream();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenIndexerCreatesDisposable()
    {
        return VerifyAsync("""
                           class Example
                           {
                               public System.IO.Stream this[int index] => new System.IO.MemoryStream();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenDisposableStructReturned()
    {
        return VerifyAsync("""
                           struct Handle : System.IDisposable
                           {
                               public void Dispose()
                               {
                               }
                           }

                           class Example
                           {
                               public Handle Value => new Handle();
                           }
                           """);
    }
}
