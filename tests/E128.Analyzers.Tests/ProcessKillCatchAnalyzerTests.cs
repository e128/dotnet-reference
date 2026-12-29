using System;
using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;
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
    public Task Silent_WhenALogicalOrFilterNamesEveryDocumentedType()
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
                    catch (Exception ex) when (ex is AggregateException || ex is NotSupportedException || (ex is Win32Exception || ex is InvalidOperationException)) { }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenALogicalOrFilterNamesOnlySomeDocumentedTypes()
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
                    catch (Exception ex) when ({|E128429:ex is AggregateException || ex is NotSupportedException|}) { }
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

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_NullContext_Throws()
    {
        var analyzer = new ProcessKillCatchAnalyzer();

        _ = Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFilterIsNotAPattern()
    {
        return AnalyzerTestRunner.VerifyAsync<ProcessKillCatchAnalyzer>("""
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
    public Task Silent_WhenFilterCoversExceptionBase()
    {
        return AnalyzerTestRunner.VerifyAsync<ProcessKillCatchAnalyzer>("""
            using System;
            using System.Diagnostics;
            class C
            {
                void M(Process process)
                {
                    try { process.Kill(true); }
                    catch (Exception ex) when (ex is Exception) { }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLegacyBinaryIsExpressionOmitsTypes()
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
            """,
            options: new AnalyzerTestOptions { LanguageVersion = LanguageVersion.CSharp8 });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFilterUsesDeclarationPattern()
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
                    catch (Exception ex) when ({|E128429:ex is Win32Exception win32|}) { }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFilterUsesParenthesizedPattern()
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
                    catch (Exception ex) when ({|E128429:ex is (Win32Exception)|}) { }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFilterUsesNullConstantPattern()
    {
        return AnalyzerTestRunner.VerifyAsync<ProcessKillCatchAnalyzer>("""
            using System;
            using System.Diagnostics;
            class C
            {
                void M(Process process)
                {
                    try { process.Kill(true); }
                    catch (Exception ex) when ({|E128429:ex is null|}) { }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFilterCoversAnUnrelatedExceptionType()
    {
        return AnalyzerTestRunner.VerifyAsync<ProcessKillCatchAnalyzer>("""
            using System;
            using System.Diagnostics;
            class C
            {
                void M(Process process)
                {
                    try { process.Kill(true); }
                    catch (Exception ex) when ({|E128429:ex is ArgumentException|}) { }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenNestedTryHasOuterCatchAll()
    {
        return AnalyzerTestRunner.VerifyAsync<ProcessKillCatchAnalyzer>("""
            using System;
            using System.ComponentModel;
            using System.Diagnostics;
            class C
            {
                void M(Process process)
                {
                    try
                    {
                        try { process.Kill(true); }
                        catch (Exception ex) when (ex is Win32Exception) { }
                    }
                    catch (Exception) { }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnotherCatchIsNarrowerThanTheMissingTypes()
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
                    catch (ArgumentException) { }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenBareCatchHandlesTheRest()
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
                    catch { }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForNonProcessKillAndVariableTreeArgument()
    {
        return AnalyzerTestRunner.VerifyAsync<ProcessKillCatchAnalyzer>("""
            using System;
            using System.ComponentModel;
            using System.Diagnostics;
            class Helper
            {
                public void Kill(bool entireProcessTree) { }
            }
            class C
            {
                void M(Process process, Helper helper, bool flag)
                {
                    try { helper.Kill(true); process.Start(); }
                    catch (Exception ex) when (ex is Win32Exception) { }
                    try { process.Kill(flag); }
                    catch (Exception ex) when (ex is Win32Exception) { }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenUnboundPatternNamesResolveByMetadataName()
    {
        return AnalyzerTestRunner.VerifyAsync<ProcessKillCatchAnalyzer>("""
            using System.Diagnostics;
            class C
            {
                void M(Process process)
                {
                    try { process.Kill(true); }
                    catch (System.Exception ex) when (ex is Win32Exception or AggregateException or NotSupportedException or InvalidOperationException) { }
                    try { process.Kill(true); }
                    catch (System.Exception ex) when (ex is Exception) { }
                }
            }
            """,
            options: new AnalyzerTestOptions { CompilerDiagnostics = CompilerDiagnostics.None });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenUnboundPatternNameIsUnknown()
    {
        return AnalyzerTestRunner.VerifyAsync<ProcessKillCatchAnalyzer>("""
            using System;
            using System.Diagnostics;
            class C
            {
                void M(Process process)
                {
                    try { process.Kill(true); }
                    catch (Exception ex) when ({|E128429:ex is MissingType|}) { }
                }
            }
            """,
            options: new AnalyzerTestOptions { CompilerDiagnostics = CompilerDiagnostics.None });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenUnboundQualifiedAndAliasedPatternNamesAreUnknown()
    {
        return AnalyzerTestRunner.VerifyAsync<ProcessKillCatchAnalyzer>("""
            using System;
            using System.Diagnostics;
            class C
            {
                void M(Process process)
                {
                    try { process.Kill(true); }
                    catch (Exception ex) when ({|E128429:ex is Missing.Nested|}) { }
                    try { process.Kill(true); }
                    catch (Exception ex) when ({|E128429:ex is global::Missing|}) { }
                }
            }
            """,
            options: new AnalyzerTestOptions { CompilerDiagnostics = CompilerDiagnostics.None });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenDeclarationPatternTypeDoesNotBind()
    {
        return AnalyzerTestRunner.VerifyAsync<ProcessKillCatchAnalyzer>("""
            using System;
            using System.Diagnostics;
            class C
            {
                void M(Process process)
                {
                    try { process.Kill(true); }
                    catch (Exception ex) when ({|E128429:ex is MissingType missing|}) { }
                }
            }
            """,
            options: new AnalyzerTestOptions { CompilerDiagnostics = CompilerDiagnostics.None });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenObjectCatchHandlesTheRest()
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
                    catch (object) { }
                }
            }
            """,
            options: new AnalyzerTestOptions { CompilerDiagnostics = CompilerDiagnostics.None });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFilterUsesPredefinedTypePattern()
    {
        return AnalyzerTestRunner.VerifyAsync<ProcessKillCatchAnalyzer>("""
            using System;
            using System.Diagnostics;
            class C
            {
                void M(Process process)
                {
                    try { process.Kill(true); }
                    catch (Exception ex) when ({|E128429:ex is int|}) { }
                }
            }
            """,
            options: new AnalyzerTestOptions { CompilerDiagnostics = CompilerDiagnostics.None });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFilterUsesParenthesizedOrPattern()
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
                    catch (Exception ex) when ({|E128429:ex is (Win32Exception or NotSupportedException)|}) { }
                }
            }
            """);
    }
}
