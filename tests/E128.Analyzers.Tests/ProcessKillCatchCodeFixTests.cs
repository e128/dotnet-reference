using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;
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
    public Task Fix_QualifiesATypeThatIsNotInScope()
    {
        return CodeFixTestRunner.RunAsync<ProcessKillCatchAnalyzer, ProcessKillCatchCodeFixProvider>(
            """
            using System;
            using System.Diagnostics;
            class C
            {
                void M(Process process)
                {
                    try { process.Kill(true); }
                    catch (Exception ex) when ({|E128429:ex is InvalidOperationException|}) { }
                }
            }
            """,
            """
            using System;
            using System.Diagnostics;
            class C
            {
                void M(Process process)
                {
                    try { process.Kill(true); }
                    catch (Exception ex) when (ex is InvalidOperationException or AggregateException or NotSupportedException or global::System.ComponentModel.Win32Exception) { }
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

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_DeclinesANonPatternFilter()
    {
        return CodeFixTestRunner.NoFixAsync<ProcessKillCatchAnalyzer, ProcessKillCatchCodeFixProvider>("""
            using System;
            using System.Diagnostics;
            class C
            {
                void M(Process process)
                {
                    try { process.Kill(true); }
                    catch (Exception ex) when ({|E128429:ex == null|}) { }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AddsMissingTypesToAnOrPatternFilter()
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
                    catch (Exception ex) when ({|E128429:ex is Win32Exception or NotSupportedException|}) { }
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
                    catch (Exception ex) when (ex is Win32Exception or NotSupportedException or AggregateException or InvalidOperationException) { }
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AddsMissingTypesToALegacyIsExpression()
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
            options: new CodeFixTestOptions
            {
                LanguageVersion = LanguageVersion.CSharp8,
                CompilerDiagnostics = CompilerDiagnostics.None,
            });
    }
}
