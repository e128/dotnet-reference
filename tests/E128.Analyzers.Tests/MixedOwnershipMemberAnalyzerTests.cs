using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class MixedOwnershipMemberAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<MixedOwnershipMemberAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenConstructorMixesInjectedAndCreatedValue()
    {
        return VerifyAsync("""
                           class C
                           {
                               private readonly System.IO.Stream {|E128354:_stream|};

                               public C(System.IO.Stream stream, bool flag)
                               {
                                   _stream = flag ? stream : new System.IO.MemoryStream();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenPublicPropertyStartsWithCreatedValue()
    {
        return VerifyAsync("""
                           class C
                           {
                               public System.IO.Stream {|E128354:Stream|} { get; set; } = new System.IO.MemoryStream();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenPublicFieldStartsWithCreatedValue()
    {
        return VerifyAsync("""
                           class C
                           {
                               public System.IDisposable {|E128354:Resource|} = new System.IO.MemoryStream();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenInitializerAndConstructorParameterMix()
    {
        return VerifyAsync("""
                           class C
                           {
                               private readonly System.IO.Stream {|E128354:_stream|} = System.IO.File.OpenRead(string.Empty);

                               public C(System.IO.Stream stream)
                               {
                                   _stream = stream;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenOnlyInjectedValue()
    {
        return VerifyAsync("""
                           class C
                           {
                               private readonly System.IO.Stream _stream;

                               public C(System.IO.Stream stream)
                               {
                                   _stream = stream;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenOnlyPrivateCreatedValue()
    {
        return VerifyAsync("""
                           class C
                           {
                               private readonly System.IO.Stream _stream = new System.IO.MemoryStream();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenGetterOnlyPropertyStartsWithCreatedValue()
    {
        return VerifyAsync("""
                           class C
                           {
                               public System.IO.Stream Stream { get; } = new System.IO.MemoryStream();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenInitOnlyPropertyStartsWithCreatedValue()
    {
        return VerifyAsync("""
                           class C
                           {
                               public System.IO.Stream Stream { get; init; } = new System.IO.MemoryStream();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenFieldIsBare()
    {
        return VerifyAsync("""
                           class C
                           {
                               public System.IDisposable Resource;
                           }
                           """);
    }
}
