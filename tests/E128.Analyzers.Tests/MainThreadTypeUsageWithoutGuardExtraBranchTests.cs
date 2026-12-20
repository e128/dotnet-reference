using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class MainThreadTypeUsageWithoutGuardExtraBranchTests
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

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<MainThreadTypeUsageWithoutGuardAnalyzer>(
            code,
            options: new AnalyzerTestOptions { Sources = [Stubs] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForUnqualifiedUseInsideAnImplementingClass()
    {
        return VerifyAsync("""
            using System;
            using Microsoft.VisualStudio.Shell.Interop;

            sealed class Sln : IVsSolution
            {
                public int SetProperty(int propid, object value) => 0;

                public string Name => string.Empty;

                public event Action Changed;

                public void Run()
                {
                    {|E128305:SetProperty|}(1, null);
                    var label = {|E128305:Name|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForNullConditionalUse()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Shell.Interop;

            class Test
            {
                void F(IVsSolution sln, IVsReference reference)
                {
                    sln?.{|E128305:SetProperty|}(1, null);
                    var name = reference?.{|E128305:Name|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenOnlyANameofCallPrecedesTheUse()
    {
        return VerifyAsync("""
            using Microsoft.VisualStudio.Shell.Interop;

            class Test
            {
                void F(IVsSolution sln)
                {
                    var label = nameof(sln);
                    sln.{|E128305:SetProperty|}(1, null);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheAwaitedSwitchIsParenthesized()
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
                    await (jtf.SwitchToMainThreadAsync());
                    IVsSolution sln = null;
                    sln.SetProperty(1000, null);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForMembersThatDoNotImplementTheMainThreadInterface()
    {
        return VerifyAsync("""
            using System;
            using Microsoft.VisualStudio.Shell.Interop;

            sealed class Sln : IVsSolution, IDisposable
            {
                public int SetProperty(int propid, object value) => 0;

                public string Name => string.Empty;

                public string Label => string.Empty;

                public event Action Changed;

                public void Dispose() { }

                public void Extra() { }
            }

            class Test
            {
                void F(Sln sln)
                {
                    sln.Dispose();
                    sln.Extra();
                    var label = sln.Label;
                }
            }
            """);
    }
}
