using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class SuppressFinalizeOnSealedTypeAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<SuppressFinalizeOnSealedTypeAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenDisposeMakesNoSuppressFinalizeCall()
    {
        return VerifyAsync("""
                           using System;

                           public sealed class C : IDisposable
                           {
                               public void Dispose()
                               {
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenDisposeBoolPathMakesNoSuppressFinalizeCall()
    {
        return VerifyAsync("""
                           using System;

                           public sealed class C : IDisposable
                           {
                               private bool isDisposed = false;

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
    public Task Silent_WhenTypeDeclaresFinalizer()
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
    public Task Silent_WhenTypeIsUnsealed()
    {
        return VerifyAsync("""
                           using System;

                           public class C : IDisposable
                           {
                               public void Dispose()
                               {
                                   GC.SuppressFinalize(this);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenBaseTypeDeclaresFinalizer()
    {
        return VerifyAsync("""
                           using System;

                           public class Base
                           {
                               ~Base()
                               {
                               }
                           }

                           public sealed class C : Base, IDisposable
                           {
                               public void Dispose()
                               {
                                   GC.SuppressFinalize(this);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSealedTypeHasNoFinalizer()
    {
        return VerifyAsync("""
                           using System;

                           public sealed class C : IDisposable
                           {
                               public void Dispose()
                               {
                                   {|E128391:GC.SuppressFinalize(this)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSealedTypeWithDisposeBoolHasNoFinalizer()
    {
        return VerifyAsync("""
                           using System;

                           public sealed class C : IDisposable
                           {
                               private bool isDisposed = false;

                               public void Dispose()
                               {
                                   this.Dispose(true);
                                   {|E128391:GC.SuppressFinalize(this)|};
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
    public Task Reports_WhenExplicitDisposeUsesAliasAndCast()
    {
        return VerifyAsync("""
                           using System;
                           using Collector = System.GC;
                           public sealed class Owner : IDisposable
                           {
                               void IDisposable.Dispose() => {|E128391:Collector.SuppressFinalize((object)this)|};
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenGcTypeIsUnrelatedOrArgumentIsNotThis()
    {
        return VerifyAsync("""
                           using System;
                           class GC { public static void SuppressFinalize(object item) { } }
                           public sealed class Owner(object other) : IDisposable
                           {
                               public void Dispose()
                               {
                                   GC.SuppressFinalize(this);
                                   System.GC.SuppressFinalize(other);
                               }
                           }
                           """);
    }
}
