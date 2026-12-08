using System.Collections.Generic;
using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class MainThreadTypeUsageWithoutGuardAnalyzerTests
{
    private const string Stubs = """
        namespace Microsoft.VisualStudio.Shell.Interop
        {
            public interface IVsSolution
            {
                int SetProperty(int propid, object value);

                string Name { get; }

                event System.Action Changed;
            }

            public interface IVsReference
            {
                string Name { get; }
            }

            public enum tagVSQuerySaveResult
            {
                Save
            }
        }

        namespace Microsoft.VisualStudio.Shell
        {
            public static class ThreadHelper
            {
                public static void ThrowIfNotOnUIThread() { }
            }
        }

        namespace Microsoft.VisualStudio.Threading
        {
            public class JoinableTaskFactory
            {
                public System.Threading.Tasks.ValueTask SwitchToMainThreadAsync() => default;
            }
        }

        """;

    private const string ConfiguredStubs = """
        namespace TestNS
        {
            public interface SingleThreadedType { void Foo(); }

            public interface FreeThreadedType { void Foo(); }
        }

        namespace TestNS2
        {
            public interface SingleThreadedType { void Foo(); }

            public interface FreeThreadedType { void Foo(); }
        }

        public static class Guards
        {
            public static void Check() { }

            public static System.Threading.Tasks.ValueTask SwitchAsync() => default;
        }

        public static class OtherGuards
        {
            public static void Check() { }
        }

        """;

    private static Task VerifyAsync(string code, AnalyzerTestOptions? options = null)
    {
        return AnalyzerTestRunner.VerifyAsync<MainThreadTypeUsageWithoutGuardAnalyzer>(
            code,
            options: new AnalyzerTestOptions
            {
                Sources = [Stubs],
                CompilerDiagnostics = options?.CompilerDiagnostics
            });
    }

    private static Task VerifyConfiguredAsync(string code, params string[] settings)
    {
        var lines = new List<string> { "is_global = true" };
        lines.AddRange(settings);

        return AnalyzerTestRunner.VerifyAsync<MainThreadTypeUsageWithoutGuardAnalyzer>(
            code,
            options: new AnalyzerTestOptions
            {
                Sources = [Stubs, ConfiguredStubs],
                AnalyzerConfig = ("/.globalconfig", string.Join('\n', lines))
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenMethodIsCalledOnMainThreadInterface()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Shell.Interop;

            class Test
            {
                void F()
                {
                    IVsSolution sln = null;
                    sln.{|E128305:SetProperty|}(1000, null);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenResultOfCallIsUsed()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Shell.Interop;

            class Test
            {
                IVsSolution Method() { return null; }

                void F()
                {
                    this.Method().{|E128305:SetProperty|}(1000, null);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenPropertyIsRead()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Shell.Interop;

            class Test
            {
                void F()
                {
                    IVsReference r = null;
                    var name = r.{|E128305:Name|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenPropertyIsReadOutsideAnyMethod()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Shell.Interop;

            class G
            {
                internal static IVsReference Ref1 = null;
            }

            class Test
            {
                string name = G.Ref1.{|E128305:Name|};
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenEventIsSubscribedAndUnsubscribed()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Shell.Interop;

            class Test
            {
                void Handler() { }

                void F(IVsSolution sln)
                {
                    sln.{|E128305:Changed|} += this.Handler;
                    sln.{|E128305:Changed|} -= this.Handler;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenObjectIsCastToMainThreadInterface()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Shell.Interop;

            class Test
            {
                void F()
                {
                    object obj1 = null;
                    var sln = ({|E128305:IVsSolution|})obj1;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenObjectIsConvertedWithAs()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Shell.Interop;

            class Test
            {
                void F()
                {
                    object obj1 = null;
                    var sln = obj1 as {|E128305:IVsSolution|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenObjectIsTestedWithIs()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Shell.Interop;

            class Test
            {
                bool F(object obj1)
                {
                    return obj1 is {|E128305:IVsSolution|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenObjectIsMatchedWithDeclarationPattern()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Shell.Interop;

            class Test
            {
                void F(object obj1)
                {
                    if (obj1 is {|E128305:IVsSolution|} sln)
                    {
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFieldInitializerCasts()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Shell.Interop;

            class A
            {
                IVsSolution solution = Get() as {|E128305:IVsSolution|};

                static object Get() => null;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFieldLambdaCasts()
    {
        return VerifyAsync("""
            using System;
            using Microsoft.VisualStudio.Shell.Interop;

            class A
            {
                Func<IVsSolution> solutionFunc = () => Get() as {|E128305:IVsSolution|};

                static object Get() => null;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenExpressionBodiedMemberUsesMainThreadType()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Shell.Interop;

            class Test
            {
                string F(IVsReference r) => r.{|E128305:Name|};

                string P(IVsReference r) { return r.{|E128305:Name|}; }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenPropertyAccessorHasNoGuard()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Shell.Interop;

            class Test
            {
                int F
                {
                    get
                    {
                        IVsSolution sln = null;
                        sln.{|E128305:SetProperty|}(1000, null);
                        return 0;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenClassMemberImplementsMainThreadInterface()
    {
        return VerifyAsync("""
            using System;
            using Microsoft.VisualStudio.Shell.Interop;

            sealed class Sln : IVsSolution
            {
                public int SetProperty(int propid, object value) => 0;

                public string Name => string.Empty;

                public event Action Changed;
            }

            class Test
            {
                void F(Sln sln)
                {
                    sln.{|E128305:SetProperty|}(1, null);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLambdaHasNoGuardEvenIfOuterMethodChecks()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Shell;
            using Microsoft.VisualStudio.Shell.Interop;

            class Test
            {
                void F()
                {
                    ThreadHelper.ThrowIfNotOnUIThread();
                    Task.Run(() =>
                    {
                        IVsSolution sln = null;
                        sln.{|E128305:SetProperty|}(1000, null);
                    });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnonymousMethodHasNoGuardEvenIfOuterMethodChecks()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Shell;
            using Microsoft.VisualStudio.Shell.Interop;

            class Test
            {
                void F()
                {
                    ThreadHelper.ThrowIfNotOnUIThread();
                    Task.Run(delegate
                    {
                        IVsSolution sln = null;
                        sln.{|E128305:SetProperty|}(1000, null);
                    });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenGuardFollowsTheUse()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Shell;
            using Microsoft.VisualStudio.Shell.Interop;

            class Test
            {
                void F()
                {
                    IVsSolution sln = null;
                    sln.{|E128305:SetProperty|}(1000, null);
                    ThreadHelper.ThrowIfNotOnUIThread();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenGuardSitsOnlyInNestedLambda()
    {
        return VerifyAsync("""
            using System;
            using Microsoft.VisualStudio.Shell;
            using Microsoft.VisualStudio.Shell.Interop;

            class Test
            {
                void F()
                {
                    Action check = () => ThreadHelper.ThrowIfNotOnUIThread();
                    IVsSolution sln = null;
                    sln.{|E128305:SetProperty|}(1000, null);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSwitchTaskIsNotAwaited()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Shell.Interop;
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                JoinableTaskFactory jtf;

                void F()
                {
                    _ = jtf.SwitchToMainThreadAsync();
                    IVsSolution sln = null;
                    sln.{|E128305:SetProperty|}(1000, null);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenThrowIfNotOnUiThreadPrecedes()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Shell;
            using Microsoft.VisualStudio.Shell.Interop;

            class Test
            {
                void F()
                {
                    ThreadHelper.ThrowIfNotOnUIThread();
                    IVsSolution sln = null;
                    sln.SetProperty(1000, null);
                    var name = sln.Name;
                }

                int Property
                {
                    get
                    {
                        ThreadHelper.ThrowIfNotOnUIThread();
                        IVsSolution sln = null;
                        sln.SetProperty(1000, null);
                        return 0;
                    }
                }

                Test()
                {
                    Microsoft.VisualStudio.Shell.ThreadHelper.ThrowIfNotOnUIThread();
                    object obj1 = null;
                    var sln = (IVsSolution)obj1;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenSwitchToMainThreadIsAwaited()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Shell.Interop;
            using Microsoft.VisualStudio.Threading;

            class Test
            {
                JoinableTaskFactory jtf;

                async Task F()
                {
                    await jtf.SwitchToMainThreadAsync();
                    IVsSolution sln = null;
                    sln.SetProperty(1000, null);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLambdaChecksTheThreadItself()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;
            using Microsoft.VisualStudio.Shell;
            using Microsoft.VisualStudio.Shell.Interop;

            class Test
            {
                void F()
                {
                    Task.Run(() =>
                    {
                        ThreadHelper.ThrowIfNotOnUIThread();
                        IVsSolution sln = null;
                        sln.SetProperty(1000, null);
                    });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCastTargetIsManagedType()
    {
        return VerifyAsync("""
            namespace TestNS
            {
                class SomeClass { }

                interface SomeInterface { }
            }

            class Test
            {
                void F()
                {
                    object obj1 = null;
                    var o1 = (TestNS.SomeClass)obj1;
                    var o2 = (TestNS.SomeInterface)obj1;
                    var a1 = (string[])obj1;
                    var a2 = obj1 as string[];
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCastTargetIsEnumFromMainThreadNamespace()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Shell.Interop;

            class Test
            {
                void F()
                {
                    int i = 0;
                    var result = (tagVSQuerySaveResult)i;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForNameofAndTypeof()
    {
        return VerifyAsync("""
            using System;
            using Microsoft.VisualStudio.Shell.Interop;

            class Test
            {
                void F()
                {
                    string a = nameof(IVsSolution.SetProperty);
                    string b = nameof(IVsSolution.Name);
                    Type c = typeof(IVsSolution);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTypeIsAnOrdinaryInterface()
    {
        return VerifyAsync("""
            interface IVsLookalike
            {
                void Foo();
            }

            class Test
            {
                void F(IVsLookalike x)
                {
                    x.Foo();
                    var y = (IVsLookalike)new object();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForCallersOfAMethodThatChecksTheThread()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Shell;
            using Microsoft.VisualStudio.Shell.Interop;

            class Test
            {
                void F()
                {
                    ThreadHelper.ThrowIfNotOnUIThread();
                    IVsSolution sln = null;
                    sln.SetProperty(1000, null);
                }

                void G()
                {
                    F();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenConfiguredTypeIsUsed()
    {
        return VerifyConfiguredAsync(
            """
            class Test
            {
                void F(TestNS.SingleThreadedType a, TestNS.FreeThreadedType b)
                {
                    a.{|E128305:Foo|}();
                    b.{|E128305:Foo|}();
                }
            }
            """,
            "e128_main_thread_affine_types = TestNS.SingleThreadedType,TestNS.FreeThreadedType");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_OnlyForTypesInTheConfiguredList()
    {
        return VerifyConfiguredAsync(
            """
            class Test
            {
                void F(TestNS.SingleThreadedType a, TestNS.FreeThreadedType b)
                {
                    a.{|E128305:Foo|}();
                    b.Foo();
                }
            }
            """,
            "e128_main_thread_affine_types = TestNS.SingleThreadedType");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenWildcardNamespaceMatchesAndExclusionSparesOneType()
    {
        return VerifyConfiguredAsync(
            """
            class Test
            {
                void F(
                    TestNS.SingleThreadedType a,
                    TestNS2.FreeThreadedType b,
                    TestNS2.SingleThreadedType c)
                {
                    a.Foo();
                    b.Foo();
                    c.{|E128305:Foo|}();
                }
            }
            """,
            "e128_main_thread_affine_types = TestNS2.*,!TestNS2.FreeThreadedType");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenConfiguredAssertingMethodPrecedes()
    {
        return VerifyConfiguredAsync(
            """
            class Test
            {
                void F(TestNS.SingleThreadedType a)
                {
                    Guards.Check();
                    a.Foo();
                }
            }
            """,
            "e128_main_thread_affine_types = TestNS.SingleThreadedType",
            "e128_main_thread_asserting_methods = Guards.Check");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSimilarlyNamedMethodOfAnotherTypePrecedes()
    {
        return VerifyConfiguredAsync(
            """
            class Test
            {
                void F(TestNS.SingleThreadedType a)
                {
                    OtherGuards.Check();
                    a.{|E128305:Foo|}();
                }
            }
            """,
            "e128_main_thread_affine_types = TestNS.SingleThreadedType",
            "e128_main_thread_asserting_methods = Guards.Check");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenConfiguredSwitchingMethodIsAwaited()
    {
        return VerifyConfiguredAsync(
            """
            using System.Threading.Tasks;

            class Test
            {
                async Task F(TestNS.SingleThreadedType a)
                {
                    await Guards.SwitchAsync();
                    a.Foo();
                }
            }
            """,
            "e128_main_thread_affine_types = TestNS.SingleThreadedType",
            "e128_main_thread_switching_methods = Guards.SwitchAsync");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenConfiguredSwitchingMethodIsNotAwaited()
    {
        return VerifyConfiguredAsync(
            """
            using System.Threading.Tasks;

            class Test
            {
                async Task G(TestNS.SingleThreadedType a)
                {
                    _ = Guards.SwitchAsync();
                    a.{|E128305:Foo|}();
                    await Task.CompletedTask;
                }
            }
            """,
            "e128_main_thread_affine_types = TestNS.SingleThreadedType",
            "e128_main_thread_switching_methods = Guards.SwitchAsync");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCompilationHasNoMainThreadTypes()
    {
        return AnalyzerTestRunner.VerifyAsync<MainThreadTypeUsageWithoutGuardAnalyzer>("""
            class Test
            {
                void F(object o)
                {
                    var s = (string)o;
                    s.ToString();
                }
            }
            """);
    }
}
