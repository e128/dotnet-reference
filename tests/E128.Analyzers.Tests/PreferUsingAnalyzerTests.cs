using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class PreferUsingAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<PreferUsingAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenATrailingDisposeFollowsACreation()
    {
        return VerifyAsync("""
                           using System.IO;

                           sealed class C
                           {
                               void M()
                               {
                                   var stream = File.OpenRead(string.Empty);
                                   var value = stream.ReadByte();
                                   {|E128358:stream.Dispose()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAFinallyDisposesACreatedLocal()
    {
        return VerifyAsync("""
                           using System.IO;

                           sealed class C
                           {
                               void M()
                               {
                                   var stream = File.OpenRead(string.Empty);
                                   try
                                   {
                                       var value = stream.ReadByte();
                                   }
                                   finally
                                   {
                                       {|E128358:stream.Dispose()|};
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheDisposeUsesConditionalAccess()
    {
        return VerifyAsync("""
                           using System.IO;

                           sealed class C
                           {
                               void M()
                               {
                                   var stream = new MemoryStream();
                                   {|E128358:stream?.Dispose()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheDisposeReceiverHasACast()
    {
        return VerifyAsync("""
                           using System;

                           sealed class C
                           {
                               void M()
                               {
                                   var resource = new Resource();
                                   {|E128358:((IDisposable)resource).Dispose()|};
                               }
                           }

                           sealed class Resource : IDisposable
                           {
                               public void Dispose()
                               {
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheScopeIsAUsingStatement()
    {
        return VerifyAsync("""
                           using System.IO;

                           sealed class C
                           {
                               void M()
                               {
                                   using (var stream = File.OpenRead(string.Empty))
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheValueComesFromAField()
    {
        return VerifyAsync("""
                           using System.IO;

                           sealed class C : System.IDisposable
                           {
                               private readonly Stream _stream = new MemoryStream();

                               public void Dispose()
                               {
                                   _stream.Dispose();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalComesFromAnArrayItem()
    {
        return VerifyAsync("""
                           using System;

                           sealed class C
                           {
                               void M()
                               {
                                   var items = new IDisposable[1];
                                   var item = items[0];
                                   item.Dispose();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalIsCaptured()
    {
        return VerifyAsync("""
                           using System;
                           using System.IO;

                           sealed class C
                           {
                               void M()
                               {
                                   var stream = new MemoryStream();
                                   Action write = () => stream.WriteByte(1);
                                   write();
                                   stream.Dispose();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalIsReassignedBeforeDispose()
    {
        return VerifyAsync("""
                           using System.IO;

                           sealed class C
                           {
                               void M()
                               {
                                   var stream = new MemoryStream();
                                   stream = new MemoryStream();
                                   stream.Dispose();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalIsUsedAfterDispose()
    {
        return VerifyAsync("""
                           using System.IO;

                           sealed class C
                           {
                               void M()
                               {
                                   var stream = new MemoryStream();
                                   stream.Dispose();
                                   stream.ReadByte();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheDisposeIsAwaited()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           sealed class C
                           {
                               async Task M()
                               {
                                   var resource = new Resource();
                                   await resource.DisposeAsync();
                               }
                           }

                           sealed class Resource : IDisposable, IAsyncDisposable
                           {
                               public void Dispose()
                               {
                               }

                               public ValueTask DisposeAsync() => default;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalHasNoCreationInitializer()
    {
        return VerifyAsync("""
                           using System.IO;

                           sealed class C
                           {
                               void M(Stream stream)
                               {
                                   stream.Dispose();
                               }
                           }
                           """);
    }
}
