using System.Threading.Tasks;
using E128.Analyzers.FileSystem;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class FileSystemPathAnalyzerOptionTests
{
    private const string OptionStub =
        "class Option<T> { public Option(string name) { } }\n" +
        "class Argument<T> { public Argument(string name) { } }\n";

    private static Task VerifyAsync(string testBody, params DiagnosticResult[] expected)
    {
        return AnalyzerTestRunner.VerifyAsync<FileSystemPathAnalyzer>(OptionStub + testBody, expected, options: new AnalyzerTestOptions { MarkupOptions = MarkupOptions.UseFirstDescriptor });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Option_StringInput_Fires()
    {
        return VerifyAsync("""
                           class C { void M() { var opt = new Option<{|E128001:string|}>("--input"); } }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Option_StringDirectory_Fires()
    {
        return VerifyAsync("""
                           class C { void M() { var opt = new Option<{|E128001:string|}>("--directory"); } }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Option_StringFile_Fires()
    {
        return VerifyAsync("""
                           class C { void M() { var opt = new Option<{|E128001:string|}>("--file"); } }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Option_StringVerbose_NoFire()
    {
        return VerifyAsync("""
                           class C { void M() { var opt = new Option<string>("--verbose"); } }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Option_PathWordsAndBareAliases_ReportWithoutMatchingUnrelatedOptions()
    {
        return VerifyAsync("""
            class C
            {
                void M()
                {
                    _ = new Option<string>("--profile");
                    _ = new Option<string>("--output-format");
                    _ = new Option<string>("--input-mode");
                    _ = new Option<{|E128001:string|}>("--output");
                    _ = new Option<{|E128001:string|}>("--output-file");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Argument_StringPath_Fires()
    {
        return VerifyAsync("""
                           class C { void M() { var arg = new Argument<{|E128001:string|}>("path"); } }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Argument_StringUrl_NoFire()
    {
        return VerifyAsync("""
                           class C { void M() { var arg = new Argument<string>("url"); } }
                           """);
    }
}
