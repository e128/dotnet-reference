using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class JoinableTaskFactoryOverloadOmittedAnalyzerTests
{
    private const string ThreadingStubs = """
        namespace Microsoft.VisualStudio.Threading
        {
            public class JoinableTaskContext
            {
            }

            public class JoinableTaskFactory
            {
                public JoinableTaskFactory(JoinableTaskContext context) { }
            }

            public sealed class AsyncLazy<T>
            {
                public AsyncLazy(System.Func<System.Threading.Tasks.Task<T>> valueFactory) { }

                public AsyncLazy(System.Func<System.Threading.Tasks.Task<T>> valueFactory, JoinableTaskFactory joinableTaskFactory) { }
            }
        }

        """;

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<JoinableTaskFactoryOverloadOmittedAnalyzer>(
            code,
            options: new AnalyzerTestOptions { Sources = [ThreadingStubs] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSiblingMethodAcceptsJoinableTaskFactory()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                void F()
                {
                    {|E128307:G|}();
                }

                void G() { }

                void G(JoinableTaskFactory jtf) { }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSiblingMethodAcceptsJoinableTaskContext()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                void F()
                {
                    {|E128307:G|}();
                }

                void G() { }

                void G(JoinableTaskContext jtc) { }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenCalledThroughMemberAccess()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                void F(Test other)
                {
                    other.{|E128307:G|}();
                }

                void G() { }

                void G(JoinableTaskFactory jtf) { }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSiblingPutsFactoryBeforeOtherParameters()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                void F()
                {
                    {|E128307:G|}(1, "x");
                }

                void G(int a, string b) { }

                void G(JoinableTaskFactory jtf, int a, string b) { }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSiblingConstructorAcceptsJoinableTaskFactory()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                void F()
                {
                    var a = new {|E128307:Apple|}();
                }
            }

            class Apple
            {
                internal Apple() { }

                internal Apple(JoinableTaskFactory jtf) { }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAsyncLazyOmitsJoinableTaskFactory()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                void F()
                {
                    var o = new {|E128307:AsyncLazy<int>|}(() => Task.FromResult(1));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTargetTypedNewOmitsJoinableTaskFactory()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                void F()
                {
                    AsyncLazy<int> o = {|E128307:new|}(() => Task.FromResult(1));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenPrivateSiblingIsAccessibleFromTheCaller()
    {
        return VerifyAsync("""
            using System;
            using Microsoft.VisualStudio.Threading;

            static class Extensions
            {
                public static void OnMainThread(Action action) => OnMainThread(null, action);

                private static void OnMainThread(JoinableTaskFactory factory, Action action) { }

                static void Bar()
                {
                    {|E128307:OnMainThread|}(() => { });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenSiblingIsInaccessibleFromTheCaller()
    {
        return VerifyAsync("""
            using System;
            using Microsoft.VisualStudio.Threading;

            static class Extensions
            {
                public static void OnMainThread(Action action) => OnMainThread(null, action);

                private static void OnMainThread(JoinableTaskFactory factory, Action action) { }
            }

            class Foo
            {
                void Bar()
                {
                    Extensions.OnMainThread(() => { });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenFactoryIsPassed()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                JoinableTaskFactory jtf;

                void F()
                {
                    G(this.jtf);
                }

                void G() { }

                void G(JoinableTaskFactory jtf) { }

                void G(JoinableTaskContext jtc) { }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenNullFactoryIsPassedExplicitly()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                void F()
                {
                    var o = new AsyncLazy<int>(() => Task.FromResult(1), null);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAsyncLazyReceivesFactory()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                JoinableTaskFactory jtf;

                void F()
                {
                    var o = new AsyncLazy<int>(() => Task.FromResult(1), jtf);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenFactoryParameterIsOptional()
    {
        return VerifyAsync("""
            using System.Runtime.InteropServices;
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                void F()
                {
                    G();
                }

                void G() { }

                void G([Optional] JoinableTaskContext jtc) { }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenFactoryParameterHasDefaultValue()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                void F()
                {
                    G(1);
                }

                void G(int a) { }

                void G(int a, JoinableTaskFactory jtf = null) { }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenSiblingIsObsolete()
    {
        return VerifyAsync("""
            using System;
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                void F()
                {
                    G();
                }

                void G() { }

                [Obsolete]
                void G(JoinableTaskContext jtc) { }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenSiblingDiffersInOtherParameters()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                void F()
                {
                    G(1);
                }

                void G(int a) { }

                void G(string a, JoinableTaskFactory jtf) { }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenSiblingTakesTwoFactoryParameters()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                void F()
                {
                    G();
                }

                void G() { }

                void G(JoinableTaskFactory jtf, JoinableTaskContext jtc) { }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenSiblingLivesOnAnotherType()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                void F(Other other)
                {
                    G();
                }

                void G() { }
            }

            class Other
            {
                void G(JoinableTaskFactory jtf) { }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCreatingTheFactoryItself()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                JoinableTaskContext jtc;

                void F()
                {
                    var jtf = new JoinableTaskFactory(jtc);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMethodIsGeneric()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                void F()
                {
                    G(1);
                }

                void G<T>(T value) { }

                void G<T>(T value, JoinableTaskFactory jtf) { }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenVsThreadingIsNotReferenced()
    {
        return AnalyzerTestRunner.VerifyAsync<JoinableTaskFactoryOverloadOmittedAnalyzer>("""
            class Factory
            {
            }

            class Test
            {
                void F()
                {
                    G();
                }

                void G() { }

                void G(Factory factory) { }
            }
            """);
    }
}
