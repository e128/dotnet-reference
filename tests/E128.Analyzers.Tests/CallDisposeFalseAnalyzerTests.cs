using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class CallDisposeFalseAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<CallDisposeFalseAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSealedFinalizerPassesTrue()
    {
        return VerifyAsync("""
                           using System;

                           public sealed class C : IDisposable
                           {
                               private bool isDisposed = false;

                               ~C()
                               {
                                   this.Dispose({|E128390:true|});
                               }

                               public void Dispose()
                               {
                                   this.Dispose(true);
                               }

                               private void Dispose(bool disposing)
                               {
                                   if (!this.isDisposed)
                                   {
                                       this.isDisposed = true;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenUnsealedFinalizerPassesTrue()
    {
        return VerifyAsync("""
                           using System;

                           public class C : IDisposable
                           {
                               private bool isDisposed = false;

                               ~C()
                               {
                                   this.Dispose(true);
                               }

                               public void Dispose()
                               {
                                   this.Dispose(true);
                               }

                               protected virtual void Dispose(bool disposing)
                               {
                                   if (!this.isDisposed)
                                   {
                                       this.isDisposed = true;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenSealedFinalizerPassesFalse()
    {
        return VerifyAsync("""
                           using System;

                           public sealed class C : IDisposable
                           {
                               private bool isDisposed = false;

                               ~C()
                               {
                                   this.Dispose(false);
                               }

                               public void Dispose()
                               {
                                   this.Dispose(true);
                                   GC.SuppressFinalize(this);
                               }

                               private void Dispose(bool disposing)
                               {
                                   if (!this.isDisposed)
                                   {
                                       this.isDisposed = true;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenNamedConstantArgumentIsTrue()
    {
        return VerifyAsync("""
                           public sealed class Owner
                           {
                               private const bool Disposing = true;
                               ~Owner() => Dispose({|E128390:disposing: Disposing|});
                               private void Dispose(bool disposing) { }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenSameNamedMethodRunsOnAnotherInstance()
    {
        return VerifyAsync("""
                           public sealed class Owner(Owner other)
                           {
                               ~Owner() => other.Dispose(true);
                               private void Dispose(bool disposing) { }
                           }
                           """);
    }
}
