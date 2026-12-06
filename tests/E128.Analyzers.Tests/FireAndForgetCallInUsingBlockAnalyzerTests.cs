using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class FireAndForgetCallInUsingBlockAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnAsyncCallUsesTheUsingResourceWithoutAwait()
    {
        return AnalyzerTestRunner.VerifyAsync<FireAndForgetCallInUsingBlockAnalyzer>("""
                           using System.IO;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(Stream destination)
                               {
                                   using (var stream = new MemoryStream())
                                   {
                                       {|E128278:stream.CopyToAsync(destination)|};
                                   }

                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheEnclosingMethodIsSynchronous()
    {
        return AnalyzerTestRunner.VerifyAsync<FireAndForgetCallInUsingBlockAnalyzer>("""
                           using System.IO;

                           class C
                           {
                               void M(Stream destination)
                               {
                                   using (var stream = new MemoryStream())
                                   {
                                       {|E128278:stream.CopyToAsync(destination)|};
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCallIsAwaited()
    {
        return AnalyzerTestRunner.VerifyAsync<FireAndForgetCallInUsingBlockAnalyzer>("""
                           using System.IO;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(Stream destination)
                               {
                                   using (var stream = new MemoryStream())
                                   {
                                       await stream.CopyToAsync(destination);
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCallDoesNotUseTheUsingResource()
    {
        return AnalyzerTestRunner.VerifyAsync<FireAndForgetCallInUsingBlockAnalyzer>("""
                           using System.IO;
                           using System.Threading.Tasks;

                           class C
                           {
                               static Task WorkAsync() => Task.CompletedTask;

                               void M()
                               {
                                   using (var stream = new MemoryStream())
                                   {
                                       WorkAsync();
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCallIsOutsideTheUsingBlock()
    {
        return AnalyzerTestRunner.VerifyAsync<FireAndForgetCallInUsingBlockAnalyzer>("""
                           using System.IO;

                           class C
                           {
                               void M(Stream destination)
                               {
                                   var stream = new MemoryStream();
                                   using (stream)
                                   {
                                   }

                                   stream.CopyToAsync(destination);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheResultIsAssignedToADiscard()
    {
        return AnalyzerTestRunner.VerifyAsync<FireAndForgetCallInUsingBlockAnalyzer>("""
                           using System.IO;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(Stream destination)
                               {
                                   using (var stream = new MemoryStream())
                                   {
                                       _ = stream.CopyToAsync(destination);
                                   }

                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCallIsInsideANestedFunction()
    {
        return AnalyzerTestRunner.VerifyAsync<FireAndForgetCallInUsingBlockAnalyzer>("""
                           using System;
                           using System.IO;

                           class C
                           {
                               void M(Stream destination)
                               {
                                   using (var stream = new MemoryStream())
                                   {
                                       Action fire = () => stream.CopyToAsync(destination);
                                       fire();
                                   }
                               }
                           }
                           """);
    }
}
