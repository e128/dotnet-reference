namespace E128.Analyzers.Tests;

/// <summary>
///     Synthetic Microsoft.VisualStudio.Threading and Microsoft.VisualStudio.Shell shapes used by
///     the E128310 through E128318 tests. The library is not a test dependency, so each test
///     compiles these stubs as an extra source.
/// </summary>
internal static class VsThreading101To110Stubs
{
    internal const string Source =
        """
        namespace Microsoft.VisualStudio.Threading
        {
            using System;
            using System.Threading;
            using System.Threading.Tasks;

            internal class JoinableTaskContext
            {
                public void VerifyIsOnMainThread() { }

                public bool IsOnMainThread => true;
            }

            internal class JoinableTaskFactory
            {
                public void Run(Func<Task> asyncMethod) { }

                public T Run<T>(Func<Task<T>> asyncMethod) { return default(T); }

                public JoinableTask RunAsync(Func<Task> asyncMethod) { return new JoinableTask(); }

                public Task SwitchToMainThreadAsync(CancellationToken cancellationToken = default(CancellationToken))
                {
                    return Task.CompletedTask;
                }
            }

            /// <summary>A task that joins the main thread.</summary>
            public class JoinableTask
            {
                /// <summary>Blocks until the task completes.</summary>
                public void Join() { }
            }

            /// <summary>A task that joins the main thread and returns a value.</summary>
            public class JoinableTask<T>
            {
                /// <summary>Blocks until the task completes.</summary>
                public T Join() { return default(T); }
            }

            internal delegate Task AsyncEventHandler(object sender, EventArgs args);

            internal delegate Task AsyncEventHandler<TEventArgs>(object sender, TEventArgs args);

            internal static class TplExtensions
            {
                public static Task CompletedTask => Task.CompletedTask;

                public static Task InvokeAsync(this AsyncEventHandler handler, object sender, EventArgs args)
                {
                    return Task.CompletedTask;
                }

                public static Task InvokeAsync<TEventArgs>(this AsyncEventHandler<TEventArgs> handler, object sender, TEventArgs args)
                {
                    return Task.CompletedTask;
                }
            }
        }

        namespace Microsoft.VisualStudio.Shell
        {
            internal static class ThreadHelper
            {
                public static Microsoft.VisualStudio.Threading.JoinableTaskFactory JoinableTaskFactory
                {
                    get { return new Microsoft.VisualStudio.Threading.JoinableTaskFactory(); }
                }

                public static void ThrowIfNotOnUIThread() { }

                public static bool CheckAccess() { return true; }
            }
        }
        """;

    internal static AnalyzerTestOptions Options { get; } = new() { Sources = [Source] };
}
