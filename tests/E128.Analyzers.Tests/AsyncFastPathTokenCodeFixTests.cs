using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class AsyncFastPathTokenCodeFixTests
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

    private static readonly CodeFixTestOptions Options =
        CodeFixTestRunner.StrictWarnings with { Sources = [Lease] };

    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<AsyncFastPathTokenAnalyzer, AsyncFastPathTokenCodeFixProvider>(
            source,
            fixedCode,
            options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_InsertsTheTokenCheckBeforeTheLockFastPath()
    {
        return VerifyFixAsync(
            """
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
            """,
            """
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
    public Task Fix_InsertsTheTokenCheckBeforeAnEarlyReturn()
    {
        return VerifyFixAsync(
            """
            using System.Threading;
            using System.Threading.Tasks;

            internal sealed class Gate
            {
                private int _active;

                public async Task<Lease> {|E128426:AcquireAsync|}(CancellationToken cancellationToken)
                {
                    if (_active == 0)
                    {
                        _active++;
                        return new Lease(this);
                    }

                    await Task.Delay(1, cancellationToken);
                    return new Lease(this);
                }
            }
            """,
            """
            using System.Threading;
            using System.Threading.Tasks;

            internal sealed class Gate
            {
                private int _active;

                public async Task<Lease> AcquireAsync(CancellationToken cancellationToken)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (_active == 0)
                    {
                        _active++;
                        return new Lease(this);
                    }

                    await Task.Delay(1, cancellationToken);
                    return new Lease(this);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheFastPathReturnsACachedLease()
    {
        return CodeFixTestRunner.NoFixAsync<AsyncFastPathTokenAnalyzer, AsyncFastPathTokenCodeFixProvider>(
            """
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
            """,
            Options);
    }
}
