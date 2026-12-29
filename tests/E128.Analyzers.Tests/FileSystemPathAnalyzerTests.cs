using System.Threading.Tasks;
using E128.Analyzers.FileSystem;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class FileSystemPathAnalyzerTests
{

    private static AnalyzerTestOptions Options => new() { MarkupOptions = MarkupOptions.UseFirstDescriptor };

    private static Task VerifyWithRecordsAsync(string code, params DiagnosticResult[] expected)
    {
        return AnalyzerTestRunner.VerifyAsync<FileSystemPathAnalyzer>(
            code,
            expected,
            options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NamePattern_PathParam_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<FileSystemPathAnalyzer>("""
                           class C { void M(string {|E128001:path|}) { } }
                           """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NamePattern_FilePathParam_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<FileSystemPathAnalyzer>("""
                           class C { void M(string {|E128001:filePath|}) { } }
                           """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NamePattern_DirectoryParam_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<FileSystemPathAnalyzer>("""
                           class C { void M(string {|E128001:directory|}) { } }
                           """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NamePattern_ConstructorParam_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<FileSystemPathAnalyzer>("""
                           class C { public C(string {|E128001:path|}) { } }
                           """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NamePattern_RecordPrimaryConstructor_PathParam_Fires()
    {
        return VerifyWithRecordsAsync("""
                                      record R(string {|E128001:htmlFilePath|}, string title);
                                      """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NamePattern_XPathParam_NoFire()
    {
        return AnalyzerTestRunner.VerifyAsync<FileSystemPathAnalyzer>("""
                           class C { void M(string xPath) { } }
                           """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NamePattern_MatchesPathWordsButNotSubstrings()
    {
        return AnalyzerTestRunner.VerifyAsync<FileSystemPathAnalyzer>("""
            class C
            {
                void Move(string direction, string dispatch, string {|E128001:log_path|}, string {|E128001:XMLPath|}) { }
            }
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UseSite_InterfaceImplementationWithFixedSignature_NoFire()
    {
        return AnalyzerTestRunner.VerifyAsync<FileSystemPathAnalyzer>("""
            using System.IO;
            interface I { void Open(string path); }
            class C : I
            {
                void I.Open(string path) => _ = new FileInfo(path);
            }
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NamePattern_MessageParam_NoFire()
    {
        return AnalyzerTestRunner.VerifyAsync<FileSystemPathAnalyzer>("""
                           class C { void M(string message) { } }
                           """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NamePattern_PathParam_NonEmptyBodyNoIO_NoFire()
    {
        return AnalyzerTestRunner.VerifyAsync<FileSystemPathAnalyzer>("""
                           class C
                           {
                               void M(string path)
                               {
                                   _ = path.Length;
                               }
                           }
                           """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NamePattern_BodylessMember_NoFire()
    {
        return AnalyzerTestRunner.VerifyAsync<FileSystemPathAnalyzer>("""
                           interface I { void M(string path); }
                           """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NamePattern_ExpressionBodiedMethod_NoFire()
    {
        return AnalyzerTestRunner.VerifyAsync<FileSystemPathAnalyzer>("""
                           class C { int M(string path) => path.Length; }
                           """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NamePattern_AbstractMember_NoFire()
    {
        return AnalyzerTestRunner.VerifyAsync<FileSystemPathAnalyzer>("""
                           abstract class C { public abstract void M(string path); }
                           """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NamePattern_Message_SuggestsAmbiguous()
    {
        const string code = """
                            class C { void M(string path) { } }
                            """;

        var expected = DiagnosticResult
            .CompilerWarning("E128001")
            .WithLocation(1, 25)
            .WithMessage("Parameter 'path' appears to represent a file system path. Consider using 'FileInfo' or 'DirectoryInfo' instead of 'string'.");

        return CSharpAnalyzerVerifier<FileSystemPathAnalyzer, DefaultVerifier>.VerifyAnalyzerAsync(code, expected);
    }
}
