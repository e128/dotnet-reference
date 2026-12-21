using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class FileStreamWithoutUseAsyncAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task ConstructorWithNoUseAsyncParameter_NoDiagnostic()
    {
        return AnalyzerTestRunner.VerifyAsync<FileStreamWithoutUseAsyncAnalyzer>("""
                           using System.IO;
                           class C
                           {
                               static void M(string path)
                               {
                                   using var stream = new FileStream(path, FileMode.Open);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UseAsyncFalse_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<FileStreamWithoutUseAsyncAnalyzer>("""
                           using System.IO;
                           class C
                           {
                               static void M(string path)
                               {
                                   using var stream = {|E128190:new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, false)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UseAsyncNamedFalse_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<FileStreamWithoutUseAsyncAnalyzer>("""
                           using System.IO;
                           class C
                           {
                               static void M(string path)
                               {
                                   using var stream = {|E128190:new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: false)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UseAsyncTrue_NoDiagnostic()
    {
        return AnalyzerTestRunner.VerifyAsync<FileStreamWithoutUseAsyncAnalyzer>("""
                           using System.IO;
                           class C
                           {
                               static void M(string path)
                               {
                                   using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, true);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NonConstantUseAsync_NoDiagnostic()
    {
        return AnalyzerTestRunner.VerifyAsync<FileStreamWithoutUseAsyncAnalyzer>("""
                           using System.IO;
                           class C
                           {
                               static void M(string path, bool useAsync)
                               {
                                   using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FileOptionsNone_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<FileStreamWithoutUseAsyncAnalyzer>("""
                           using System.IO;
                           class C
                           {
                               static void M(string path)
                               {
                                   using var stream = {|E128190:new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.None)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FileOptionsAsynchronous_NoDiagnostic()
    {
        return AnalyzerTestRunner.VerifyAsync<FileStreamWithoutUseAsyncAnalyzer>("""
                           using System.IO;
                           class C
                           {
                               static void M(string path)
                               {
                                   using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.Asynchronous);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FileOptionsAsynchronousCombinedWithAnotherFlag_NoDiagnostic()
    {
        return AnalyzerTestRunner.VerifyAsync<FileStreamWithoutUseAsyncAnalyzer>("""
                           using System.IO;
                           class C
                           {
                               static void M(string path)
                               {
                                   using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FileOptionsNamedAsynchronous_NoDiagnostic()
    {
        return AnalyzerTestRunner.VerifyAsync<FileStreamWithoutUseAsyncAnalyzer>("""
                           using System.IO;
                           class C
                           {
                               static void M(string path)
                               {
                                   using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, options: FileOptions.Asynchronous);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NonConstantFileOptions_NoDiagnostic()
    {
        return AnalyzerTestRunner.VerifyAsync<FileStreamWithoutUseAsyncAnalyzer>("""
                           using System.IO;
                           class C
                           {
                               static void M(string path, FileOptions options)
                               {
                                   using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, options);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SafeFileHandleOverload_NoDiagnostic()
    {
        return AnalyzerTestRunner.VerifyAsync<FileStreamWithoutUseAsyncAnalyzer>("""
                           using System.IO;
                           using Microsoft.Win32.SafeHandles;
                           class C
                           {
                               static void M(SafeFileHandle handle)
                               {
                                   using var stream = new FileStream(handle, FileAccess.Read);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UserTypeNamedFileStream_NoDiagnostic()
    {
        return AnalyzerTestRunner.VerifyAsync<FileStreamWithoutUseAsyncAnalyzer>("""
                           using System.IO;
                           class FileStream
                           {
                               public FileStream(string path)
                               {
                               }
                           }
                           class C
                           {
                               static void M(string path)
                               {
                                   var stream = new FileStream(path);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fires_WhenUseAsyncIsAParenthesizedFalse()
    {
        return AnalyzerTestRunner.VerifyAsync<FileStreamWithoutUseAsyncAnalyzer>("""
            using System.IO;
            class C
            {
                static void M(string path)
                {
                    using var stream = {|E128190:new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, (false))|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fires_WhenOptionsAreACastOfZero()
    {
        return AnalyzerTestRunner.VerifyAsync<FileStreamWithoutUseAsyncAnalyzer>("""
            using System.IO;
            class C
            {
                static void M(string path)
                {
                    using var stream = {|E128190:new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, (FileOptions)0)|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenOptionsAreACastOfTheAsynchronousBit()
    {
        return AnalyzerTestRunner.VerifyAsync<FileStreamWithoutUseAsyncAnalyzer>("""
            using System.IO;
            class C
            {
                static void M(string path)
                {
                    using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, (FileOptions)0x40000000);
                }
            }
            """);
    }

    private static Task VerifyWithReferencesAsync(ReferenceAssemblies references, string code)
    {
        return AnalyzerTestRunner.VerifyAsync<FileStreamWithoutUseAsyncAnalyzer>(
            code,
            options: new AnalyzerTestOptions
            {
                References = references,
                CompilerDiagnostics = CompilerDiagnostics.None
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCompilationHasNoFileStream()
    {
        return VerifyWithReferencesAsync(
            ReferenceAssemblies.NetStandard.NetStandard10,
            """
            class C
            {
                void M()
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCompilationHasNoFileOptions()
    {
        return VerifyWithReferencesAsync(
            ReferenceAssemblies.NetStandard.NetStandard10,
            """
            namespace System.IO
            {
                public class FileStream
                {
                    public FileStream(string path, bool useAsync)
                    {
                    }
                }
            }

            class C
            {
                void M(string path)
                {
                    _ = new System.IO.FileStream(path, false);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenFileOptionsHasNoAsynchronousMember()
    {
        return VerifyWithReferencesAsync(
            ReferenceAssemblies.Net.Net100,
            """
            namespace System.IO
            {
                public enum FileOptions
                {
                    None = 0
                }
            }

            class C
            {
                void M(string path)
                {
                    _ = new System.IO.FileStream(path, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.Read, 4096, false);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheAsynchronousMemberIsZero()
    {
        return VerifyWithReferencesAsync(
            ReferenceAssemblies.Net.Net100,
            """
            namespace System.IO
            {
                public enum FileOptions
                {
                    None = 0,
                    Asynchronous = 0
                }
            }

            class C
            {
                void M(string path)
                {
                    _ = new System.IO.FileStream(path, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.Read, 4096, false);
                }
            }
            """);
    }
}
