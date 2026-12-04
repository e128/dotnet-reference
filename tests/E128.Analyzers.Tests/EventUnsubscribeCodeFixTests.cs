using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class EventUnsubscribeCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<EventSubscriptionLeakAnalyzer, EventUnsubscribeCodeFixProvider>(source, fixedCode);
    }

    private static Task VerifyNoFixAsync(string code)
    {
        return CodeFixTestRunner.NoFixAsync<EventSubscriptionLeakAnalyzer, EventUnsubscribeCodeFixProvider>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_AppendsTheUnsubscribeToDispose()
    {
        return VerifyFixAsync(
            """
            using System;
            class Publisher
            {
                public event EventHandler? Changed;
            }
            class C : IDisposable
            {
                private readonly Publisher _publisher = new();
                public void Start()
                {
                    {|E128176:_publisher.Changed += OnChanged|};
                }
                public void Dispose()
                {
                }
                private void OnChanged(object? sender, EventArgs e)
                {
                }
            }
            """,
            """
            using System;
            class Publisher
            {
                public event EventHandler? Changed;
            }
            class C : IDisposable
            {
                private readonly Publisher _publisher = new();
                public void Start()
                {
                    _publisher.Changed += OnChanged;
                }
                public void Dispose()
                {
                    _publisher.Changed -= OnChanged;
                }
                private void OnChanged(object? sender, EventArgs e)
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_AppendsTheThisQualifiedHandler()
    {
        return VerifyFixAsync(
            """
            using System;
            class Publisher
            {
                public event EventHandler? Changed;
            }
            class C : IDisposable
            {
                private readonly Publisher _publisher = new();
                public void Start()
                {
                    {|E128176:_publisher.Changed += this.Handle|};
                }
                public void Dispose()
                {
                }
                private void Handle(object? sender, EventArgs e)
                {
                }
            }
            """,
            """
            using System;
            class Publisher
            {
                public event EventHandler? Changed;
            }
            class C : IDisposable
            {
                private readonly Publisher _publisher = new();
                public void Start()
                {
                    _publisher.Changed += this.Handle;
                }
                public void Dispose()
                {
                    _publisher.Changed -= this.Handle;
                }
                private void Handle(object? sender, EventArgs e)
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_AppendsTheUnsubscribeToDisposeAndDisposeAsyncCore()
    {
        return VerifyFixAsync(
            """
            using System;
            using System.Threading.Tasks;
            class Publisher
            {
                public event EventHandler? Changed;
            }
            class C : IDisposable, IAsyncDisposable
            {
                private readonly Publisher _publisher = new();
                public void Start()
                {
                    {|E128176:_publisher.Changed += OnChanged|};
                }
                public void Dispose() { }
                public ValueTask DisposeAsync() => DisposeAsyncCore();
                protected virtual ValueTask DisposeAsyncCore()
                {
                    return default;
                }
                private void OnChanged(object? sender, EventArgs e) { }
            }
            """,
            """
            using System;
            using System.Threading.Tasks;
            class Publisher
            {
                public event EventHandler? Changed;
            }
            class C : IDisposable, IAsyncDisposable
            {
                private readonly Publisher _publisher = new();
                public void Start()
                {
                    _publisher.Changed += OnChanged;
                }
                public void Dispose() {
                    _publisher.Changed -= OnChanged;
                }
                public ValueTask DisposeAsync() => DisposeAsyncCore();
                protected virtual ValueTask DisposeAsyncCore()
                {
                    _publisher.Changed -= OnChanged;
                    return default;
                }
                private void OnChanged(object? sender, EventArgs e) { }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_AppendsBeforeATrailingReturnStatement()
    {
        return VerifyFixAsync(
            """
            using System;
            using System.Threading.Tasks;
            class Publisher
            {
                public event EventHandler? Changed;
            }
            class C : IDisposable
            {
                private readonly Publisher _publisher = new();
                public void Start()
                {
                    {|E128176:_publisher.Changed += OnChanged|};
                }
                public void Dispose()
                {
                    _count = 0;
                    return;
                }
                private int _count;
                private void OnChanged(object? sender, EventArgs e)
                {
                }
            }
            """,
            """
            using System;
            using System.Threading.Tasks;
            class Publisher
            {
                public event EventHandler? Changed;
            }
            class C : IDisposable
            {
                private readonly Publisher _publisher = new();
                public void Start()
                {
                    _publisher.Changed += OnChanged;
                }
                public void Dispose()
                {
                    _count = 0;
                    _publisher.Changed -= OnChanged;
                    return;
                }
                private int _count;
                private void OnChanged(object? sender, EventArgs e)
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheHandlerIsALambda()
    {
        return VerifyNoFixAsync(
            """
            using System;
            class Publisher
            {
                public event EventHandler? Changed;
            }
            class C : IDisposable
            {
                private readonly Publisher _publisher = new();
                private int _count;
                public void Start()
                {
                    {|E128176:_publisher.Changed += (s, e) => _count++|};
                }
                public void Dispose()
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenThePublisherFieldIsStatic()
    {
        return VerifyNoFixAsync(
            """
            using System;
            class Publisher
            {
                public event EventHandler? Changed;
            }
            class C : IDisposable
            {
                private static readonly Publisher Publisher = new();
                public void Start()
                {
                    {|E128176:Publisher.Changed += OnChanged|};
                }
                public void Dispose()
                {
                }
                private void OnChanged(object? sender, EventArgs e)
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_LeavesAStaticDisposeOverloadUntouched()
    {
        return VerifyFixAsync(
            """
            using System;
            class Publisher
            {
                public event EventHandler? Changed;
            }
            class C : IDisposable
            {
                private readonly Publisher _publisher = new();
                public void Start()
                {
                    {|E128176:_publisher.Changed += OnChanged|};
                }
                public void Dispose()
                {
                }
                private static void Dispose(bool disposing)
                {
                }
                private void OnChanged(object? sender, EventArgs e)
                {
                }
            }
            """,
            """
            using System;
            class Publisher
            {
                public event EventHandler? Changed;
            }
            class C : IDisposable
            {
                private readonly Publisher _publisher = new();
                public void Start()
                {
                    _publisher.Changed += OnChanged;
                }
                public void Dispose()
                {
                    _publisher.Changed -= OnChanged;
                }
                private static void Dispose(bool disposing)
                {
                }
                private void OnChanged(object? sender, EventArgs e)
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheTypeDeclaresNoDisposeMethod()
    {
        return VerifyNoFixAsync(
            """
            using System;
            class Publisher
            {
                public event EventHandler? Changed;
            }
            class Base : IDisposable
            {
                public void Dispose()
                {
                }
            }
            class C : Base
            {
                private readonly Publisher _publisher = new();
                public void Start()
                {
                    {|E128176:_publisher.Changed += OnChanged|};
                }
                private void OnChanged(object? sender, EventArgs e)
                {
                }
            }
            """);
    }
}
