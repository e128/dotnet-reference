using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ProcessKillCatchCodeFixTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AddsMissingTypesToAnIsPatternFilter()
    {
        return CodeFixTestRunner.RunAsync<ProcessKillCatchAnalyzer, ProcessKillCatchCodeFixProvider>(
            """
            using System;
            using System.ComponentModel;
            using System.Diagnostics;
            class C
            {
                void M(Process process)
                {
                    try { process.Kill(true); }
                    catch (Exception ex) when ({|E128429:ex is Win32Exception|}) { }
                }
            }
            """,
            """
            using System;
            using System.ComponentModel;
            using System.Diagnostics;
            class C
            {
                void M(Process process)
                {
                    try { process.Kill(true); }
                    catch (Exception ex) when (ex is Win32Exception or AggregateException or NotSupportedException or InvalidOperationException) { }
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_DeclinesANegatedPatternFilter()
    {
        return CodeFixTestRunner.NoFixAsync<ProcessKillCatchAnalyzer, ProcessKillCatchCodeFixProvider>("""
            using System;
            using System.Diagnostics;
            class C
            {
                void M(Process process)
                {
                    try { process.Kill(true); }
                    catch (Exception ex) when ({|E128429:ex is not InvalidOperationException|}) { }
                }
            }
            """);
    }
}
