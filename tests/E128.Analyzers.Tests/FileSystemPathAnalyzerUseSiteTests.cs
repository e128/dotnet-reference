using System.Threading.Tasks;
using E128.Analyzers.FileSystem;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class FileSystemPathAnalyzerUseSiteTests
{
    private static Task VerifyAsync(string testCode, params DiagnosticResult[] expected)
    {
        return AnalyzerTestRunner.VerifyAsync<FileSystemPathAnalyzer>(testCode, expected, options: new AnalyzerTestOptions { MarkupOptions = MarkupOptions.UseFirstDescriptor });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UseSite_FileReadAllText_NoFire()
    {
        return VerifyAsync("""
                           using System.IO;
                           class C
                           {
                               void M(string p)
                               {
                                   File.ReadAllText(p);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UseSite_DirectoryGetFiles_NoFire()
    {
        return VerifyAsync("""
                           using System.IO;
                           class C
                           {
                               void M(string p)
                               {
                                   Directory.GetFiles(p);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UseSite_NewFileInfo_FiresAsFileInfo()
    {
        return VerifyAsync("""
                           using System.IO;
                           class C
                           {
                               void M(string {|E128001:p|})
                               {
                                   _ = new FileInfo(p);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UseSite_NewStreamReader_FiresAsFileInfo()
    {
        return VerifyAsync("""
                           using System.IO;
                           class C
                           {
                               void M(string {|E128001:p|})
                               {
                                   _ = new StreamReader(p);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UseSite_ReassignedAlias_DoesNotReportOriginalParameter()
    {
        return AnalyzerTestRunner.VerifyAsync<FileSystemPathAnalyzer>("""
            using System.IO;
            class C
            {
                void Open(string input, string {|E128001:other|})
                {
                    var path = input;
                    path = "fixed";
                    _ = new FileInfo(path);
                    var alias = other;
                    _ = new FileInfo(alias);
                }
            }
            """, options: new AnalyzerTestOptions { MarkupOptions = MarkupOptions.UseFirstDescriptor });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UseSite_PathCombineThenFileInfo_FiresOneHop()
    {
        return VerifyAsync("""
                           using System.IO;
                           class C
                           {
                               void M(string {|E128001:p|})
                               {
                                   var combined = Path.Combine(p, "sub");
                                   _ = new FileInfo(combined);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UseSite_MessageParam_NoFire()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(string message) { }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UseSite_FileUsage_MessageSuggestsFileInfo()
    {
        const string code = """
                            using System.IO;
                            class C
                            {
                                void M(string p)
                                {
                                    _ = new FileInfo(p);
                                }
                            }
                            """;

        var expected = DiagnosticResult
            .CompilerWarning("E128001")
            .WithLocation(4, 19)
            .WithMessage("Parameter 'p' appears to represent a file path. Consider using 'FileInfo' instead of 'string'.");

        return VerifyAsync(code, expected);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UseSite_PathCombineChain_FiresAtAnyDepth()
    {
        return VerifyAsync("""
                           using System.IO;
                           class C
                           {
                               void M(string {|E128001:p|})
                               {
                                   var first = Path.Combine(p, "a");
                                   var second = Path.Combine(first, "b");
                                   var third = Path.Combine(second, "c");
                                   _ = new FileInfo(third);
                               }
                           }
                           """);
    }
}
