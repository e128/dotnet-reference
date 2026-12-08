using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class AsyncEventHandlerInvokedDirectlyAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncEventHandlerInvokedDirectlyAnalyzer>(
            code,
            options: VsThreading101To110Stubs.Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAsyncEventIsRaisedDirectly()
    {
        return VerifyAsync("""
                           using System;
                           using Microsoft.VisualStudio.Threading;

                           class Test<T> where T : EventArgs
                           {
                               event AsyncEventHandler<T> handler1;
                               event AsyncEventHandler<EventArgs> handler2;
                               event AsyncEventHandler handler3;

                               void F()
                               {
                                   {|E128315:handler1(this, null)|};
                                   {|E128315:handler2(this, null)|};
                                   {|E128315:handler3(this, null)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAsyncEventIsRaisedThroughInvoke()
    {
        return VerifyAsync("""
                           using System;
                           using Microsoft.VisualStudio.Threading;

                           class Test<T> where T : EventArgs
                           {
                               event AsyncEventHandler<T> handler1;
                               event AsyncEventHandler<EventArgs> handler2;
                               event AsyncEventHandler handler3;

                               void F()
                               {
                                   {|E128315:handler1.Invoke(this, null)|};
                                   {|E128315:handler2.Invoke(this, null)|};
                                   {|E128315:handler3.Invoke(this, null)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenDelegateFieldIsInvokedThroughThis()
    {
        return VerifyAsync("""
                           using System;
                           using Microsoft.VisualStudio.Threading;

                           class Test<T> where T : EventArgs
                           {
                               AsyncEventHandler<T> handler1;
                               AsyncEventHandler<EventArgs> handler2;
                               AsyncEventHandler handler3;

                               void F()
                               {
                                   {|E128315:this.handler1.Invoke(this, null)|};
                                   {|E128315:this.handler2.Invoke(this, null)|};
                                   {|E128315:this.handler3.Invoke(this, null)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenDelegateIsLocalVariableOrParameter()
    {
        return VerifyAsync("""
                           using System;
                           using Microsoft.VisualStudio.Threading;

                           class Test<T> where T : EventArgs
                           {
                               void F(AsyncEventHandler<T> parameter)
                               {
                                   AsyncEventHandler<EventArgs> handler2 = null;
                                   AsyncEventHandler handler3 = null;
                                   {|E128315:parameter(this, null)|};
                                   {|E128315:handler2(this, null)|};
                                   {|E128315:handler3(this, null)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenDelegateIsProperty()
    {
        return VerifyAsync("""
                           using System;
                           using Microsoft.VisualStudio.Threading;

                           class Test<T> where T : EventArgs
                           {
                               AsyncEventHandler<T> handler1 { get; set; }

                               AsyncEventHandler handler3 { get; set; }

                               void F()
                               {
                                   {|E128315:handler1(this, null)|};
                                   {|E128315:handler3(this, null)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenHandlerComesFromInvocationList()
    {
        return VerifyAsync("""
                           using System;
                           using System.Linq;
                           using Microsoft.VisualStudio.Threading;

                           class Test<T> where T : EventArgs
                           {
                               event AsyncEventHandler<T> handler1;
                               event AsyncEventHandler handler3;

                               void F()
                               {
                                   handler1.GetInvocationList().Cast<AsyncEventHandler<T>>().Select(h => {|E128315:h(this, null)|});
                                   handler3.GetInvocationList().Cast<AsyncEventHandler>().Select(h => {|E128315:h(this, null)|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenHandlerIsLazyValueOrArrayElement()
    {
        return VerifyAsync("""
                           using System;
                           using System.Linq;
                           using Microsoft.VisualStudio.Threading;

                           class Test<T> where T : EventArgs
                           {
                               Lazy<AsyncEventHandler<EventArgs>> lazy;

                               void F(AsyncEventHandler[] handlers)
                               {
                                   {|E128315:lazy.Value(this, null)|};
                                   handlers.Select(h => {|E128315:h(this, null)|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenInvokeAsyncExtensionRaisesHandler()
    {
        return VerifyAsync("""
                           using System;
                           using Microsoft.VisualStudio.Threading;

                           class Test<T> where T : EventArgs
                           {
                               event AsyncEventHandler<T> handler1;
                               event AsyncEventHandler<EventArgs> handler2;
                               event AsyncEventHandler handler3;

                               void F(AsyncEventHandler parameter)
                               {
                                   handler1.InvokeAsync(this, null);
                                   handler2.InvokeAsync(this, null);
                                   handler3.InvokeAsync(this, null);
                                   parameter.InvokeAsync(this, null);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenInvokeAsyncImplementationCallsHandler()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncEventHandlerInvokedDirectlyAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           namespace Microsoft.VisualStudio.Threading
                           {
                               public delegate Task AsyncEventHandler(object sender, EventArgs args);

                               public delegate Task AsyncEventHandler<TEventArgs>(object sender, TEventArgs args);

                               class TplExtensions
                               {
                                   static void InvokeAsync(AsyncEventHandler<EventArgs> handler2, AsyncEventHandler handler3)
                                   {
                                       handler2(null, null);
                                       handler3(null, null);
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenOtherDelegateOrNonInvokeMemberIsUsed()
    {
        return VerifyAsync("""
                           using System;
                           using Microsoft.VisualStudio.Threading;

                           class Test<T> where T : EventArgs
                           {
                               event AsyncEventHandler<T> handler1;
                               event EventHandler plain;

                               void F()
                               {
                                   handler1.Equals(null);
                                   plain(this, EventArgs.Empty);
                                   plain.Invoke(this, EventArgs.Empty);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenUserDefinesItsOwnAsyncEventHandler()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncEventHandlerInvokedDirectlyAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;

                           namespace Contoso
                           {
                               public delegate Task AsyncEventHandler(object sender, EventArgs args);

                               class Test
                               {
                                   AsyncEventHandler handler;

                                   void F()
                                   {
                                       handler(this, null);
                                   }
                               }
                           }
                           """);
    }
}
