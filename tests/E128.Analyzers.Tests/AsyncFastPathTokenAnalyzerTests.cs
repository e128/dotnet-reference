using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class AsyncFastPathTokenAnalyzerTests
{
    private const string Lease = """
                                 internal sealed class Lease
                                 {
                                     public Lease(object owner)
                                     {
                                         _ = owner;
                                     }
                                 }
                                 """;

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncFastPathTokenAnalyzer>(
            code,
            options: new AnalyzerTestOptions { Sources = [Lease] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLockFastPathReturnsANewLeaseBeforeTokenCheck()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using System.Threading.Tasks;

                           internal sealed class Gate
                           {
                               private readonly object _lock = new();
                               private int _active;

                               public async Task<Lease> {|E128426:AcquireAsync|}(CancellationToken cancellationToken)
                               {
                                   lock (_lock)
                                   {
                                       if (_active == 0)
                                       {
                                           _active++;
                                           return new Lease(this);
                                       }
                                   }

                                   await Task.Delay(1, cancellationToken);
                                   return new Lease(this);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenEarlyReturnReturnsACachedLeaseBeforeTokenCheck()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using System.Threading.Tasks;

                           internal sealed class Gate
                           {
                               private readonly Lease _cached = new(new object());
                               private int _active = 1;

                               public async Task<Lease> {|E128426:AcquireAsync|}(CancellationToken cancellationToken)
                               {
                                   if (_active == 0)
                                   {
                                       return _cached;
                                   }

                                   await Task.Delay(1, cancellationToken);
                                   return new Lease(this);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenTokenIsCheckedFirst()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using System.Threading.Tasks;

                           internal sealed class Gate
                           {
                               private readonly object _lock = new();
                               private int _active;

                               public async Task<Lease> AcquireAsync(CancellationToken cancellationToken)
                               {
                                   cancellationToken.ThrowIfCancellationRequested();
                                   lock (_lock)
                                   {
                                       if (_active == 0)
                                       {
                                           _active++;
                                           return new Lease(this);
                                       }
                                   }

                                   await Task.Delay(1, cancellationToken);
                                   return new Lease(this);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenTokenIsCheckedInsideTheLock()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using System.Threading.Tasks;

                           internal sealed class Gate
                           {
                               private readonly object _lock = new();
                               private int _active;

                               public async Task<Lease> AcquireAsync(CancellationToken cancellationToken)
                               {
                                   lock (_lock)
                                   {
                                       cancellationToken.ThrowIfCancellationRequested();
                                       if (_active == 0)
                                       {
                                           _active++;
                                           return new Lease(this);
                                       }
                                   }

                                   await Task.Delay(1, cancellationToken);
                                   return new Lease(this);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenFirstReturnPassesTheTokenToTheCall()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using System.Threading.Tasks;

                           internal sealed class Gate
                           {
                               public async Task<Lease> AcquireAsync(CancellationToken cancellationToken)
                               {
                                   return await WaitAsync(cancellationToken);
                               }

                               private static async Task<Lease> WaitAsync(CancellationToken token)
                               {
                                   await Task.Delay(1, token);
                                   return new Lease(token);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenReturnTypeIsNotAnAcquiredResource()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using System.Threading.Tasks;

                           internal sealed class Gate
                           {
                               private int _active;

                               public async Task<int> AcquireAsync(CancellationToken cancellationToken)
                               {
                                   if (_active == 0)
                                   {
                                       return 1;
                                   }

                                   await Task.Delay(1, cancellationToken);
                                   return 2;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenMethodHasNoTokenParameter()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;

                           internal sealed class Gate
                           {
                               private int _active;

                               public async Task<Lease> AcquireAsync()
                               {
                                   if (_active == 0)
                                   {
                                       return new Lease(this);
                                   }

                                   await Task.Delay(1);
                                   return new Lease(this);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenMethodNeverObservesTheToken()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using System.Threading.Tasks;

                           internal sealed class Gate
                           {
                               private int _active;

                               public async Task<Lease> AcquireAsync(CancellationToken cancellationToken)
                               {
                                   if (_active == 0)
                                   {
                                       return new Lease(this);
                                   }

                                   await Task.Delay(1);
                                   return new Lease(this);
                               }
                           }
                           """);
    }
}
