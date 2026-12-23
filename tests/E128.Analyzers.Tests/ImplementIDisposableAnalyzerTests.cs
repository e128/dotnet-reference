using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ImplementIDisposableAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<ImplementIDisposableAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenConstructorAssignsFileFactory()
    {
        return VerifyAsync("""
                           class Owner
                           {
                               private readonly System.IO.Stream _stream;

                               public Owner()
                               {
                                   _stream = {|E128351:System.IO.File.OpenRead("a")|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenGetterOnlyPropertyCreatesDisposable()
    {
        return VerifyAsync("""
                           class Owner
                           {
                               public System.IO.MemoryStream Stream { get; } = {|E128351:new System.IO.MemoryStream()|};
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenConstructorAssignsFreshSameTypeFactory()
    {
        return VerifyAsync("""
                           class Owner
                           {
                               private readonly System.IO.MemoryStream _stream;

                               public Owner()
                               {
                                   _stream = {|E128351:Create()|};
                               }

                               private static System.IO.MemoryStream Create() => new System.IO.MemoryStream();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTypeImplementsDisposable()
    {
        return VerifyAsync("""
                           class Owner : System.IDisposable
                           {
                               private readonly System.IO.Stream _stream = System.IO.File.OpenRead("a");

                               public void Dispose()
                               {
                                   _stream.Dispose();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenConstructorAssignsCreatedValue()
    {
        return VerifyAsync("""
                           class Owner
                           {
                               private readonly System.IO.MemoryStream _stream;

                               public Owner()
                               {
                                   _stream = new System.IO.MemoryStream();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenStaticFieldHoldsFileFactory()
    {
        return VerifyAsync("""
                           class Owner
                           {
                               private static readonly System.IO.Stream Stream = System.IO.File.OpenRead("a");
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenFieldStoresBorrowedConstructorParameter()
    {
        return VerifyAsync("""
                           class Owner
                           {
                               private readonly System.IO.Stream _stream;

                               public Owner(System.IO.Stream stream)
                               {
                                   _stream = stream;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenConvertedFileFactoryAssignedInConstructor()
    {
        return VerifyAsync("""
                           class Owner
                           {
                               private readonly System.IDisposable _resource;

                               public Owner()
                               {
                                   _resource = {|E128351:(System.IDisposable)System.IO.File.OpenRead("a")|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThePartialPartsSplitTheFieldAndTheConstructor()
    {
        return AnalyzerTestRunner.VerifyAsync<ImplementIDisposableAnalyzer>(
        [
            """
            partial class Owner
            {
                private readonly System.IO.Stream _stream;
            }
            """,
            """
            partial class Owner
            {
                public Owner()
                {
                    _stream = {|E128351:System.IO.File.OpenRead("a")|};
                }
            }
            """,
        ]);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnotherPartialPartImplementsIDisposable()
    {
        return AnalyzerTestRunner.VerifyAsync<ImplementIDisposableAnalyzer>(
        [
            """
            partial class Owner
            {
                private readonly System.IO.Stream _stream = System.IO.File.OpenRead("a");
            }
            """,
            """
            partial class Owner : System.IDisposable
            {
                public void Dispose() => _stream.Dispose();
            }
            """,
        ]);
    }
}
