using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ReturnCreatedAndCachedAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<ReturnCreatedAndCachedAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnIfReturnsAFieldAndACreatedValue()
    {
        return VerifyAsync("""
                           using System;
                           using System.IO;

                           sealed class C
                           {
                               private readonly IDisposable _cached;

                               public C(IDisposable cached) => _cached = cached;

                               public IDisposable {|E128355:M|}(bool condition)
                               {
                                   if (condition)
                                   {
                                       return _cached;
                                   }

                                   return File.OpenRead(string.Empty);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenATernaryReturnsACreationAndAConstructorParameter()
    {
        return VerifyAsync("""
                           using System;
                           using System.IO;

                           sealed class C(IDisposable cached)
                           {
                               public IDisposable {|E128355:M|}(bool condition)
                                   => condition ? new MemoryStream() : cached;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenACoalesceReturnsAConstructorParameterAndACreation()
    {
        return VerifyAsync("""
                           using System;
                           using System.IO;

                           sealed class C(IDisposable cached)
                           {
                               public IDisposable {|E128355:M|}() => cached ?? new MemoryStream();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAConversionWrapsTheCreation()
    {
        return VerifyAsync("""
                           using System;
                           using System.IO;

                           sealed class C
                           {
                               private readonly Stream _stream;

                               public C(Stream stream) => _stream = stream;

                               public IDisposable {|E128355:Get|}(bool fresh)
                                   => fresh ? (IDisposable)new MemoryStream() : _stream;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheConditionIsConstant()
    {
        return VerifyAsync("""
                           using System;
                           using System.IO;

                           sealed class C(IDisposable cached)
                           {
                               public IDisposable M() => true ? cached : new MemoryStream();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenBothBranchesCreateAValue()
    {
        return VerifyAsync("""
                           using System;
                           using System.IO;

                           sealed class C
                           {
                               public IDisposable M(bool condition)
                                   => condition ? new MemoryStream() : File.OpenRead(string.Empty);
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheParameterBelongsToAGivenMethod()
    {
        return VerifyAsync("""
                           using System;
                           using System.IO;

                           sealed class C
                           {
                               public IDisposable M(IDisposable given) => given ?? new MemoryStream();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheMethodReturnsOnlyAStoredValue()
    {
        return VerifyAsync("""
                           using System;

                           sealed class C(IDisposable cached)
                           {
                               public IDisposable M() => cached;
                           }
                           """);
    }
}
