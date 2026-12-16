using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class CallDisposeTrueAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<CallDisposeTrueAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenUnsealedVirtualOverloadExists()
    {
        return VerifyAsync("""
                           using System;

                           public class C : IDisposable
                           {
                               private bool isDisposed = false;

                               public void Dispose()
                               {
                                   this.Dispose(false);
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
    public Task Reports_WhenSealedDisposePassesFalse()
    {
        return VerifyAsync("""
                           using System;

                           public sealed class C : IDisposable
                           {
                               private bool isDisposed = false;

                               public void Dispose()
                               {
                                   this.Dispose({|E128389:false|});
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
    public Task Silent_WhenDisposePassesTrue()
    {
        return VerifyAsync("""
                           using System;

                           public class C : IDisposable
                           {
                               private bool isDisposed = false;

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
    public Task Silent_WhenSealedTypeHasFinalizer()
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
    public Task Silent_WhenDisposeIsAbstract()
    {
        return VerifyAsync("""
                           using System;

                           public abstract class C : IDisposable
                           {
                               public abstract void Dispose();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAbstractOverloadUsesNamedArgument()
    {
        return VerifyAsync("""
                           using System;

                           public abstract class C : IDisposable
                           {
                               public void Dispose()
                               {
                                   this.Dispose(disposing: true);
                                   GC.SuppressFinalize(this);
                               }

                               protected abstract void Dispose(bool disposing);
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenUnsealedExplicitImplementationUsesNamedFalseConstant()
    {
        return VerifyAsync("""
                           using DisposeContract = System.IDisposable;
                           public class Owner : DisposeContract
                           {
                               private const bool Finalizing = false;
                               void DisposeContract.Dispose() => Dispose({|E128389:disposing: Finalizing|});
                               private void Dispose(bool disposing) { }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCallRunsOnAnotherInstance()
    {
        return VerifyAsync("""
                           using System;
                           public sealed class Owner(Owner other) : IDisposable
                           {
                               public void Dispose() => other.Dispose(false);
                               private void Dispose(bool disposing) { }
                           }
                           """);
    }
}
