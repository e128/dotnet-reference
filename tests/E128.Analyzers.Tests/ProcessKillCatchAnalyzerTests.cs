using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ProcessKillCatchAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFilterOmitsDocumentedTypes()
    {
        return AnalyzerTestRunner.VerifyAsync<ProcessKillCatchAnalyzer>("""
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
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFilterExcludesATypeInsteadOfIncludingTheSet()
    {
        return AnalyzerTestRunner.VerifyAsync<ProcessKillCatchAnalyzer>("""
            using System;
            using System.Diagnostics;
            class C
            {
                void M(Process process)
                {
                    try { process.Kill(entireProcessTree: true); }
                    catch (Exception ex) when ({|E128429:ex is not InvalidOperationException|}) { }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenFilterCoversEveryDocumentedType()
    {
        return AnalyzerTestRunner.VerifyAsync<ProcessKillCatchAnalyzer>("""
            using System;
            using System.ComponentModel;
            using System.Diagnostics;
            class C
            {
                void M(Process process)
                {
                    try { process.Kill(true); }
                    catch (Exception ex) when (ex is AggregateException or NotSupportedException or Win32Exception or InvalidOperationException) { }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenACatchAllHandlesTheRest()
    {
        return AnalyzerTestRunner.VerifyAsync<ProcessKillCatchAnalyzer>("""
            using System;
            using System.ComponentModel;
            using System.Diagnostics;
            class C
            {
                void M(Process process)
                {
                    try { process.Kill(true); }
                    catch (Exception ex) when (ex is Win32Exception) { }
                    catch (Exception) { }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForUnfilteredAndNonTreeKills()
    {
        return AnalyzerTestRunner.VerifyAsync<ProcessKillCatchAnalyzer>("""
            using System;
            using System.ComponentModel;
            using System.Diagnostics;
            class C
            {
                void M(Process process)
                {
                    try { process.Kill(true); }
                    catch (Exception) { }
                    try { process.Kill(false); }
                    catch (Exception ex) when (ex is Win32Exception) { }
                    try { process.Kill(); }
                    catch (Exception ex) when (ex is Win32Exception) { }
                }
            }
            """);
    }
}
