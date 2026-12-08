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

            public class JoinableTaskContext
            {
                public void VerifyIsOnMainThread() { }

                public bool IsOnMainThread => true;
            }

            public class JoinableTaskFactory
            {
                public void Run(Func<Task> asyncMethod) { }

                public T Run<T>(Func<Task<T>> asyncMethod) { return default(T); }

                public JoinableTask RunAsync(Func<Task> asyncMethod) { return new JoinableTask(); }

                public Task SwitchToMainThreadAsync(CancellationToken cancellationToken = default(CancellationToken))
                {
                    return Task.CompletedTask;
                }
            }

            public class JoinableTask
            {
                public void Join() { }
            }

            public class JoinableTask<T>
            {
                public T Join() { return default(T); }
            }

            public delegate Task AsyncEventHandler(object sender, EventArgs args);

            public delegate Task AsyncEventHandler<TEventArgs>(object sender, TEventArgs args);

            public static class TplExtensions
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
            public static class ThreadHelper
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
