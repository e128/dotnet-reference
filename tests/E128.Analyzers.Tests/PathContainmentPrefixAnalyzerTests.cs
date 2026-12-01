using System.Threading.Tasks;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class PathContainmentPrefixAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheFullNameIsTestedAgainstABareRoot()
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>("""
                           using System.IO;

                           class C
                           {
                               void Run(FileInfo file, string root)
                               {
                                   if ([|file.FullName.StartsWith(root)|]) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheResolvedLocalIsTestedAgainstABareRoot()
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>("""
                           using System.IO;

                           class C
                           {
                               void Run(FileInfo file, string root)
                               {
                                   var path = Path.GetFullPath(file.FullName);
                                   if ([|path.StartsWith(root)|]) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheComparisonUsesStringComparison()
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>("""
                           using System;
                           using System.IO;

                           class C
                           {
                               void Run(FileInfo file, string root)
                               {
                                   if ([|file.FullName.StartsWith(root, StringComparison.Ordinal)|]) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheRootIsReassignedWithoutASeparator()
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>("""
                           using System.IO;

                           class C
                           {
                               void Run(FileInfo file, string root)
                               {
                                   var safeRoot = root + Path.DirectorySeparatorChar;
                                   safeRoot = root;
                                   if ([|file.FullName.StartsWith(safeRoot)|]) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheRootAppendsASeparator()
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>("""
                           using System;
                           using System.IO;

                           class C
                           {
                               void Run(FileInfo file, string root)
                               {
                                   if (file.FullName.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal)) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheRootAppendsASeparatorLiteral()
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>("""
                           using System.IO;

                           class C
                           {
                               void Run(FileInfo file, string root)
                               {
                                   if (file.FullName.StartsWith(root + "/")) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheRootIsTrimmedThenSeparated()
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>("""
                           using System.IO;

                           class C
                           {
                               void Run(FileInfo file, string root)
                               {
                                   if (file.FullName.StartsWith(Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar)) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAParameterReceivesOnlySafeRoots()
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>("""
                           using System.IO;

                           class C
                           {
                               void Run(FileInfo file, string directory)
                               {
                                   var root = directory + Path.DirectorySeparatorChar;
                                   if (IsInside(file, root)) { }
                               }

                               static bool IsInside(FileInfo file, string root)
                               {
                                   return file.FullName.StartsWith(root);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAParameterReceivesAnUnsafeRoot()
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>("""
                           using System.IO;

                           class C
                           {
                               void Run(FileInfo file, string directory)
                               {
                                   if (IsInside(file, directory)) { }
                               }

                               static bool IsInside(FileInfo file, string root)
                               {
                                   return [|file.FullName.StartsWith(root)|];
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheRootIsAppendedWithASeparatorAssignment()
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>("""
                           using System.IO;

                           class C
                           {
                               void Run(FileInfo file, string directory)
                               {
                                   var root = directory;
                                   if (!root.EndsWith(Path.DirectorySeparatorChar))
                                   {
                                       root += Path.DirectorySeparatorChar;
                                   }

                                   if (file.FullName.StartsWith(root)) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheSeparatorAppendIsUnguarded()
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>("""
                           using System.IO;

                           class C
                           {
                               void Run(FileInfo file, string directory, bool condition)
                               {
                                   var root = directory;
                                   if (condition)
                                   {
                                       root += Path.DirectorySeparatorChar;
                                   }

                                   if ([|file.FullName.StartsWith(root)|]) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheRootIsGuardedByASeparatorConditional()
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>("""
                           using System.IO;

                           class C
                           {
                               void Run(FileInfo file, string directory)
                               {
                                   var root = Path.EndsInDirectorySeparator(directory)
                                       ? directory
                                       : directory + Path.DirectorySeparatorChar;

                                   if (file.FullName.StartsWith(root)) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheRootLocalAppendsASeparator()
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>("""
                           using System.IO;

                           class C
                           {
                               void Run(FileInfo file, string root)
                               {
                                   string safeRoot;
                                   safeRoot = root + Path.DirectorySeparatorChar;
                                   if (file.FullName.StartsWith(safeRoot)) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheRootIsAnInterpolatedStringWithASeparator()
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>("""
                           using System.IO;

                           class C
                           {
                               void Run(FileInfo file, string root)
                               {
                                   if (file.FullName.StartsWith($"{root}/")) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheFieldIsReassignedToASafeValue()
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>("""
                           using System.IO;

                           class C
                           {
                               private string _path = Path.GetFullPath("x");

                               void Run(string root)
                               {
                                   _path = "/safe";
                                   if (_path.StartsWith(root)) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheReceiverIsNotAResolvedPath()
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>("""
                           class C
                           {
                               void Run(string name, string prefix)
                               {
                                   if (name.StartsWith(prefix)) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheOverloadTakesAChar()
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>("""
                           using System.IO;

                           class C
                           {
                               void Run(FileInfo file)
                               {
                                   if (file.FullName.StartsWith('/')) { }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_WrapsTheRootWithASeparator()
    {
        return CodeFixTestRunner.RunAsync<PathContainmentPrefixAnalyzer, PathContainmentPrefixCodeFixProvider>(
            """
            using System.IO;

            class C
            {
                void Run(FileInfo file, string root)
                {
                    if ([|file.FullName.StartsWith(root)|]) { }
                }
            }
            """,
            """
            using System.IO;

            class C
            {
                void Run(FileInfo file, string root)
                {
                    if (file.FullName.StartsWith(Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar)) { }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_UsesTheQualifiedPathWithoutAUsing()
    {
        return RunWithoutTreeCheckAsync(
            """
            class C
            {
                void Run(System.IO.FileInfo file, string root)
                {
                    if ([|file.FullName.StartsWith(root)|]) { }
                }
            }
            """,
            """
            class C
            {
                void Run(System.IO.FileInfo file, string root)
                {
                    if (file.FullName.StartsWith(System.IO.Path.TrimEndingDirectorySeparator(root) + System.IO.Path.DirectorySeparatorChar)) { }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_KeepsTheQualifiedPathWhenAMemberNamedPathShadowsIt()
    {
        return RunWithoutTreeCheckAsync(
            """
            using System.IO;

            class C
            {
                string Path => "unused";

                void Run(FileInfo file, string root)
                {
                    if ([|file.FullName.StartsWith(root)|]) { }
                }
            }
            """,
            """
            using System.IO;

            class C
            {
                string Path => "unused";

                void Run(FileInfo file, string root)
                {
                    if (file.FullName.StartsWith(System.IO.Path.TrimEndingDirectorySeparator(root) + System.IO.Path.DirectorySeparatorChar)) { }
                }
            }
            """);
    }

    private static Task RunWithoutTreeCheckAsync(string source, string fixedCode)
    {
        var test = new CSharpCodeFixTest<PathContainmentPrefixAnalyzer, PathContainmentPrefixCodeFixProvider, DefaultVerifier>
        {
            TestCode = source,
            FixedCode = fixedCode,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net100,
            CodeActionValidationMode = CodeActionValidationMode.None,
        };

        return test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheRootIsANullableString()
    {
        return CodeFixTestRunner.NoFixAsync<PathContainmentPrefixAnalyzer, PathContainmentPrefixCodeFixProvider>(
            """
            #nullable enable

            using System.IO;

            class C
            {
                void Run(FileInfo file, string? root)
                {
                    if ([|file.FullName.StartsWith(root)|]) { }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WithoutCrashing_WhenTheRootFieldIsDeclaredInAnotherFile()
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>(
            """
            using System.IO;

            class C
            {
                bool Ok(string p) => [|Path.GetFullPath(p).StartsWith(Roots.Upload)|];
            }
            """,
            options: new AnalyzerTestOptions { Sources = ["static class Roots { public static readonly string Upload = \"/srv/upload\"; }"] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WithoutCrashing_WhenTheConstRootInAnotherFileEndsWithASeparator()
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>(
            """
            using System.IO;

            class C
            {
                bool Ok(string p) => Path.GetFullPath(p).StartsWith(Roots.Upload);
            }
            """,
            options: new AnalyzerTestOptions { Sources = ["static class Roots { public const string Upload = \"/srv/upload/\"; }"] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WithoutCrashing_WhenAPartialDeclarationInAnotherFileHoldsTheRoot()
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>(
            """
            using System.IO;

            partial class C
            {
                bool Ok(string p) => [|Path.GetFullPath(p).StartsWith(Root)|];
            }
            """,
            options: new AnalyzerTestOptions { Sources = ["partial class C { string Root { get; set; } = \"/srv/\"; C() { Root = \"/data/\"; } }"] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheSeparatorIsAppendedBeforeAnInnerBlock()
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>("""
            using System.IO;

            class C
            {
                void Run(string dir, string[] files)
                {
                    var root = Path.GetFullPath(dir);
                    root += Path.DirectorySeparatorChar;
                    foreach (var file in files)
                    {
                        if (!Path.GetFullPath(file).StartsWith(root)) { }
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheSeparatorIsRemovedBeforeAnInnerBlock()
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>("""
            using System.IO;

            class C
            {
                void Run(string dir, string[] files)
                {
                    var root = dir + Path.DirectorySeparatorChar;
                    root = dir;
                    foreach (var file in files)
                    {
                        if (![|Path.GetFullPath(file).StartsWith(root)|]) { }
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenARecursiveWalkerPassesTheSameRootDown()
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>("""
            using System.IO;

            class C
            {
                void Start(string dir) => Walk(dir, Path.GetFullPath(dir) + Path.DirectorySeparatorChar);

                private static void Walk(string current, string root)
                {
                    if (!Path.GetFullPath(current).StartsWith(root)) { return; }

                    foreach (var child in Directory.GetDirectories(current))
                    {
                        Walk(child, root);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnInternalMethodHasACallerInAnotherFile()
    {
        return AnalyzerTestRunner.VerifyAsync<PathContainmentPrefixAnalyzer>(
            """
            using System.IO;

            class C
            {
                internal static bool Under(string path, string root) => [|Path.GetFullPath(path).StartsWith(root)|];

                static bool Ok(string path) => Under(path, "/srv/data/");
            }
            """,
            options: new AnalyzerTestOptions { Sources = ["class U { static bool Bad(string p) => C.Under(p, \"/srv/data\"); }"] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnUnrelatedPartialPartExistsInAnotherFile()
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
            options: new AnalyzerTestOptions { Sources = ["partial class Store { void Generated() { } }"] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnotherPartialPartAssignsTheRoot()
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
            options: new AnalyzerTestOptions { Sources = ["partial class Store { static void Reset(string x) { Root = x; } }"] });
    }
}
