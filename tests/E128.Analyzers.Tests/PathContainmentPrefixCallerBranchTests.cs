using System.Threading.Tasks;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class PathContainmentPrefixCallerBranchTests
{
    private const string Usings = """
                                  using System;
                                  using System.IO;


                                  """;

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>(Usings + code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAPrivateMethodGetsANamedSafeArgument()
    {
        return VerifyAsync("""
                           class C
                           {
                               void Entry(FileInfo f)
                               {
                                   Inside(file: f, root: "/safe/");
                               }

                               private static bool Inside(FileInfo file, string root) => file.FullName.StartsWith(root);
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenACallerOmitsTheRootArgument()
    {
        return VerifyAsync("""
                           class C
                           {
                               void Entry(FileInfo f)
                               {
                                   Inside(f);
                               }

                               private static bool Inside(FileInfo file, string root = "/data") => [|file.FullName.StartsWith(root)|];
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheMethodIsAnExtensionOrHasNoCallers()
    {
        return VerifyAsync("""
                           static class Ext
                           {
                               private static bool Inside(this FileInfo file, string root) => [|file.FullName.StartsWith(root)|];

                               private static bool Alone(FileInfo file, string root) => [|file.FullName.StartsWith(root)|];

                               static bool Use(FileInfo f) => f.Inside("/data");
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnUnresolvedCallSitsBesideASafeCaller()
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>(
            Usings + """
                     class C
                     {
                         void Entry(FileInfo f)
                         {
                             Inside(f, "/safe/");
                             Missing(f);
                         }

                         private static bool Inside(FileInfo file, string root) => file.FullName.StartsWith(root);
                     }
                     """,
            options: new AnalyzerTestOptions { CompilerDiagnostics = CompilerDiagnostics.None });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenALongCallerChainEndsInABareRoot()
    {
        return VerifyAsync("""
                           class C
                           {
                               private static bool M0(FileInfo f, string r0) => [|f.FullName.StartsWith(r0)|];
                               private static bool M1(FileInfo f, string r1) => M0(f, r1);
                               private static bool M2(FileInfo f, string r2) => M1(f, r2);
                               private static bool M3(FileInfo f, string r3) => M2(f, r3);
                               private static bool M4(FileInfo f, string r4) => M3(f, r4);
                               private static bool M5(FileInfo f, string r5) => M4(f, r5);
                               private static bool M6(FileInfo f, string r6) => M5(f, r6);
                               private static bool M7(FileInfo f, string r7) => M6(f, r7);
                               private static bool M8(FileInfo f, string r8) => M7(f, r8);
                               private static bool M9(FileInfo f, string r9) => M8(f, r9);
                               private static bool M10(FileInfo f, string r10) => M9(f, r10);
                               static bool Top(FileInfo f) => M10(f, "/data");

                               private static bool S0(FileInfo f, string r) => f.FullName.StartsWith(r);
                               static bool S1(FileInfo f) => S0(f, "/safe/");
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAForeignPartNamesOnlyOtherIdentifiers()
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>(
            """
            using System.IO;

            partial class Store
            {
                private static readonly string Root = Path.GetFullPath("/data") + Path.DirectorySeparatorChar;

                public bool Contains(string p) => Path.GetFullPath(p).StartsWith(Root);
            }
            """,
            options: new AnalyzerTestOptions { Sources = ["using System; partial class Store { void Log() { Console.WriteLine(1); } }"] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAForeignPartAssignsTheRootAfterOtherIdentifiers()
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>(
            """
            using System.IO;

            partial class Store
            {
                private static string Root = Path.GetFullPath("/data") + Path.DirectorySeparatorChar;

                public bool Contains(string p) => [|Path.GetFullPath(p).StartsWith(Root)|];
            }
            """,
            options: new AnalyzerTestOptions { Sources = ["using System; partial class Store { static void Reset() { Console.WriteLine(1); Root = \"/x\"; } }"] });
    }
}
