using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DiskRoundtripUserDefinedFileTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForUserDefinedFileAndFileStreamTypesOutsideSystemIo()
    {
        return AnalyzerTestRunner.VerifyAsync<DiskRoundtripAnalyzer>("""
            class File
            {
                public static void WriteAllText(string path, string contents) { }

                public static string ReadAllText(string path) => string.Empty;

                public static void Create(string path) { }
            }

            class FileStream
            {
                public FileStream(string path, int mode) { }
            }

            class C
            {
                string M(string path, string content)
                {
                    File.WriteAllText(path, content);
                    File.Create(path);
                    var stream = new FileStream(path, 1);
                    return File.ReadAllText(path);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAUserDefinedFileTypeSitsBesideTheRealRoundTrip()
    {
        return AnalyzerTestRunner.VerifyAsync<DiskRoundtripAnalyzer>("""
            using System.IO;

            namespace Helpers
            {
                static class Log
                {
                    public static void WriteAllText(string path, string contents) { }
                }
            }

            class C
            {
                string M(string path, string content)
                {
                    Helpers.Log.WriteAllText(path, content);
                    File.WriteAllText(path, content);
                    return {|E128064:File.ReadAllText(path)|};
                }
            }
            """);
    }
}
