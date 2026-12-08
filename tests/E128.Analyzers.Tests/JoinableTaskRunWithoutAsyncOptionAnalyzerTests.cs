using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class JoinableTaskRunWithoutAsyncOptionAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<JoinableTaskRunWithoutAsyncOptionAnalyzer>(
            code,
            options: VsThreading101To110Stubs.Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenPublicVoidMethodRunsJoinableTaskFactory()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.VisualStudio.Threading;

                           public class Test
                           {
                               JoinableTaskFactory jtf;

                               public void Foo()
                               {
                                   jtf.{|E128313:Run|}(async delegate
                                   {
                                       await Task.Yield();
                                   });
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenPublicMethodReturnsValueFromRun()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.VisualStudio.Threading;

                           public class Test
                           {
                               JoinableTaskFactory jtf;

                               public int Foo()
                               {
                                   return jtf.{|E128313:Run|}(async () =>
                                   {
                                       await Task.Yield();
                                       return 1;
                                   });
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenProtectedMethodOfPublicTypeRunsJoinableTaskFactory()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.VisualStudio.Threading;

                           public class Test
                           {
                               JoinableTaskFactory jtf;

                               protected void Foo()
                               {
                                   jtf.{|E128313:Run|}(() => TplExtensions.CompletedTask);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenOnlyAnInternalAsyncSiblingExists()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.VisualStudio.Threading;

                           public class Test
                           {
                               JoinableTaskFactory jtf;

                               public void Foo()
                               {
                                   jtf.{|E128313:Run|}(async delegate
                                   {
                                       await FooAsync();
                                   });
                               }

                               internal async Task FooAsync()
                               {
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenOnlyAnExplicitInterfaceAsyncSiblingExists()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.VisualStudio.Threading;

                           public interface IService
                           {
                               Task ClearAsync();
                           }

                           public class Service : IService
                           {
                               Task IService.ClearAsync() { return Task.CompletedTask; }
                           }

                           public static class ServiceExtensions
                           {
                               private static readonly JoinableTaskFactory Jtf = new JoinableTaskFactory();

                               public static void Clear(this Service service)
                                   => Jtf.{|E128313:Run|}(() => ((IService)service).ClearAsync());
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenPublicAsyncSiblingExists()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.VisualStudio.Threading;

                           public class Test
                           {
                               JoinableTaskFactory jtf;

                               public void Foo()
                               {
                                   jtf.Run(async delegate
                                   {
                                       await FooAsync();
                                   });
                               }

                               public async Task FooAsync()
                               {
                                   await Task.Yield();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenPublicAsyncSiblingExistsOnBaseType()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.VisualStudio.Threading;

                           public class Base
                           {
                               public Task FooAsync() { return Task.CompletedTask; }
                           }

                           public class Test : Base
                           {
                               JoinableTaskFactory jtf;

                               public void Foo()
                               {
                                   jtf.Run(() => FooAsync());
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenInternalMethodRunsJoinableTaskFactory()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.VisualStudio.Threading;

                           public class Test
                           {
                               JoinableTaskFactory jtf;

                               internal void Foo()
                               {
                                   jtf.Run(async delegate
                                   {
                                       await Task.Yield();
                                   });
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenPublicMethodOfInternalTypeRunsJoinableTaskFactory()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.VisualStudio.Threading;

                           class Test
                           {
                               JoinableTaskFactory jtf;

                               public void Foo()
                               {
                                   jtf.Run(() => TplExtensions.CompletedTask);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenPublicMethodReturnsTask()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.VisualStudio.Threading;

                           public class Test
                           {
                               JoinableTaskFactory jtf;

                               public Task Foo()
                               {
                                   jtf.Run(() => TplExtensions.CompletedTask);
                                   return Task.CompletedTask;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenPublicExtensionMethodHasAsyncInstanceMethod()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.VisualStudio.Threading;

                           public interface IService
                           {
                               Task ClearAsync(string category);
                           }

                           public static class ServiceExtensions
                           {
                               private static readonly JoinableTaskFactory Jtf = new JoinableTaskFactory();

                               public static void Clear(this IService service, string category)
                                   => Jtf.Run(() => service.ClearAsync(category));
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenPublicExtensionMethodHasInheritedAsyncInstanceMethod()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.VisualStudio.Threading;

                           public class ServiceBase
                           {
                               public Task ClearAsync(string category) { return Task.CompletedTask; }
                           }

                           public class Service : ServiceBase
                           {
                           }

                           public static class ServiceExtensions
                           {
                               private static readonly JoinableTaskFactory Jtf = new JoinableTaskFactory();

                               public static void Clear(this Service service, string category)
                                   => Jtf.Run(() => service.ClearAsync(category));
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRunSitsInsideLambda()
    {
        return VerifyAsync("""
                           using System;
                           using Microsoft.VisualStudio.Threading;

                           public class Test
                           {
                               JoinableTaskFactory jtf;

                               public void Foo()
                               {
                                   Action action = () => jtf.Run(() => TplExtensions.CompletedTask);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRunBelongsToAnotherType()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           public class Other
                           {
                               public void Run(Func<Task> work) { }
                           }

                           public class Test
                           {
                               Other other;

                               public void Foo()
                               {
                                   other.Run(() => Task.CompletedTask);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenJoinableTaskJoinRunsInPublicMethod()
    {
        return VerifyAsync("""
                           using Microsoft.VisualStudio.Threading;

                           public class Test
                           {
                               public void Foo(JoinableTask joinableTask)
                               {
                                   joinableTask.Join();
                               }
                           }
                           """);
    }
}
