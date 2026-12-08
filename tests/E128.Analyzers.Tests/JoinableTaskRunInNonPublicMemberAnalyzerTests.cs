using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class JoinableTaskRunInNonPublicMemberAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<JoinableTaskRunInNonPublicMemberAnalyzer>(
            code,
            options: VsThreading101To110Stubs.Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenRunInImplicitlyPrivateMethod()
    {
        return VerifyAsync("""
                           using Microsoft.VisualStudio.Threading;

                           class Test
                           {
                               JoinableTaskFactory jtf;

                               void F()
                               {
                                   jtf.{|E128311:Run|}(() => TplExtensions.CompletedTask);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenRunInExplicitlyInternalMethod()
    {
        return VerifyAsync("""
                           using Microsoft.VisualStudio.Threading;

                           class Test
                           {
                               JoinableTaskFactory jtf;

                               internal void F()
                               {
                                   jtf.{|E128311:Run|}(() => TplExtensions.CompletedTask);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenRunInPublicMethodOfInternalType()
    {
        return VerifyAsync("""
                           using Microsoft.VisualStudio.Threading;

                           class Test
                           {
                               JoinableTaskFactory jtf;

                               public void F()
                               {
                                   jtf.{|E128311:Run|}(() => TplExtensions.CompletedTask);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenRunInProtectedMethodOfInternalType()
    {
        return VerifyAsync("""
                           using Microsoft.VisualStudio.Threading;

                           class Test
                           {
                               JoinableTaskFactory jtf;

                               protected void F()
                               {
                                   jtf.{|E128311:Run|}(() => TplExtensions.CompletedTask);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenRunInPublicConstructorOfInternalType()
    {
        return VerifyAsync("""
                           using Microsoft.VisualStudio.Threading;

                           class Test
                           {
                               JoinableTaskFactory jtf;

                               public Test()
                               {
                                   jtf.{|E128311:Run|}(() => TplExtensions.CompletedTask);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenRunThroughMultiPartMemberAccess()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.VisualStudio.Threading;

                           class Other
                           {
                               internal static JoinableTaskFactory factory;
                           }

                           class Test
                           {
                               JoinableTaskFactory jtf;

                               void F()
                               {
                                   object v = Other.factory.{|E128311:Run|}(async () => { await Task.Yield(); return new object(); });
                                   jtf.{|E128311:Run|}(async delegate { await Task.Yield(); });
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenJoinCalledInPrivateMethod()
    {
        return VerifyAsync("""
                           using Microsoft.VisualStudio.Threading;

                           class Test
                           {
                               void F(JoinableTask joinableTask, JoinableTask<int> typedTask)
                               {
                                   if (joinableTask is not null)
                                   {
                                       joinableTask.{|E128311:Join|}();
                                   }

                                   typedTask.{|E128311:Join|}();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenRunInExplicitImplementationOfInternalInterface()
    {
        return VerifyAsync("""
                           using Microsoft.VisualStudio.Threading;

                           interface IFoo
                           {
                               void F();
                           }

                           class Test : IFoo
                           {
                               JoinableTaskFactory jtf;

                               void IFoo.F()
                               {
                                   jtf.{|E128311:Run|}(() => TplExtensions.CompletedTask);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenRunInImplicitImplementationOfInternalInterface()
    {
        return VerifyAsync("""
                           using Microsoft.VisualStudio.Threading;

                           interface IFoo
                           {
                               void F();
                           }

                           class Test : IFoo
                           {
                               JoinableTaskFactory jtf;

                               public void F()
                               {
                                   jtf.{|E128311:Run|}(() => TplExtensions.CompletedTask);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRunInPublicMethodOfPublicType()
    {
        return VerifyAsync("""
                           using Microsoft.VisualStudio.Threading;

                           public class Test
                           {
                               JoinableTaskFactory jtf;

                               public void F()
                               {
                                   jtf.Run(() => TplExtensions.CompletedTask);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRunInProtectedMethodOfPublicType()
    {
        return VerifyAsync("""
                           using Microsoft.VisualStudio.Threading;

                           public class Test
                           {
                               JoinableTaskFactory jtf;

                               protected void F()
                               {
                                   jtf.Run(() => TplExtensions.CompletedTask);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRunInPublicConstructorOfPublicType()
    {
        return VerifyAsync("""
                           using Microsoft.VisualStudio.Threading;

                           public class Test
                           {
                               JoinableTaskFactory jtf;

                               public Test()
                               {
                                   jtf.Run(() => TplExtensions.CompletedTask);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMethodReturnsTask()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Microsoft.VisualStudio.Threading;

                           class Test
                           {
                               JoinableTaskFactory jtf;

                               public Task F()
                               {
                                   jtf.Run(() => TplExtensions.CompletedTask);
                                   return Task.CompletedTask;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRunInEntryPointMain()
    {
        return VerifyAsync("""
                           using Microsoft.VisualStudio.Threading;

                           class Program
                           {
                               static JoinableTaskFactory jtf;

                               static void Main()
                               {
                                   jtf.Run(() => TplExtensions.CompletedTask);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRunInExplicitImplementationOfPublicInterface()
    {
        return VerifyAsync("""
                           using Microsoft.VisualStudio.Threading;

                           public interface IFoo
                           {
                               void F();
                           }

                           class Test : IFoo
                           {
                               JoinableTaskFactory jtf;

                               void IFoo.F()
                               {
                                   jtf.Run(() => TplExtensions.CompletedTask);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRunInImplicitImplementationOfPublicInterface()
    {
        return VerifyAsync("""
                           using Microsoft.VisualStudio.Threading;

                           public interface IFoo
                           {
                               void F();
                           }

                           class Test : IFoo
                           {
                               JoinableTaskFactory jtf;

                               public void F()
                               {
                                   jtf.Run(() => TplExtensions.CompletedTask);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRunInsideLambdaOrAnonymousMethod()
    {
        return VerifyAsync("""
                           using System;
                           using Microsoft.VisualStudio.Threading;

                           class Test
                           {
                               JoinableTaskFactory jtf;

                               void F()
                               {
                                   Action first = () => jtf.Run(() => TplExtensions.CompletedTask);
                                   Action second = delegate { jtf.Run(() => TplExtensions.CompletedTask); };
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRunAndJoinBelongToOtherTypes()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;
                           using Microsoft.VisualStudio.Threading;

                           class Other
                           {
                               internal void Run(Func<Task> asyncMethod) { }

                               internal void Join() { }
                           }

                           class Test
                           {
                               void F(Other other)
                               {
                                   other.Run(() => TplExtensions.CompletedTask);
                                   other.Join();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenThreadingLibraryIsAbsent()
    {
        return AnalyzerTestRunner.VerifyAsync<JoinableTaskRunInNonPublicMemberAnalyzer>("""
                           class Test
                           {
                               void Run() { }

                               void F()
                               {
                                   Run();
                               }
                           }
                           """);
    }
}
