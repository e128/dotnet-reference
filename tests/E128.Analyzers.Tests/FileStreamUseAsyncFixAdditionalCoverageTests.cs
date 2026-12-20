using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class FileStreamUseAsyncFixAdditionalCoverageTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_ReplacesAParenthesizedFalseArgument()
    {
        return CodeFixTestRunner.RunAsync<FileStreamWithoutUseAsyncAnalyzer, FileStreamUseAsyncCodeFixProvider>(
            """
            using System.IO;
            using System.Threading.Tasks;
            class C
            {
                async Task M(string path)
                {
                    var stream = {|E128190:new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, (false))|};
                    await stream.FlushAsync();
                }
            }
            """,
            """
            using System.IO;
            using System.Threading.Tasks;
            class C
            {
                async Task M(string path)
                {
                    var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, true);
                    await stream.FlushAsync();
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenFalseComesFromAConstantIdentifier()
    {
        return CodeFixTestRunner.NoFixAsync<FileStreamWithoutUseAsyncAnalyzer, FileStreamUseAsyncCodeFixProvider>(
            """
            using System.IO;
            using System.Threading.Tasks;
            class C
            {
                async Task M(string path)
                {
                    const bool useAsync = false;
                    var stream = {|E128190:new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync)|};
                    await stream.FlushAsync();
                }
            }
            """,
            CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AddsTheAsyncFlagToANamedOptionsArgument()
    {
        return CodeFixTestRunner.RunAsync<FileStreamWithoutUseAsyncAnalyzer, FileStreamUseAsyncCodeFixProvider>(
            """
            using System.IO;
            using System.Threading.Tasks;
            class C
            {
                async Task M(string path)
                {
                    var stream = {|E128190:new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, options: FileOptions.None)|};
                    await stream.FlushAsync();
                }
            }
            """,
            """
            using System.IO;
            using System.Threading.Tasks;
            class C
            {
                async Task M(string path)
                {
                    var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, options: FileOptions.None | FileOptions.Asynchronous);
                    await stream.FlushAsync();
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AddsTheAsyncFlagToTheEntireConditional()
    {
        return CodeFixTestRunner.RunAsync<FileStreamWithoutUseAsyncAnalyzer, FileStreamUseAsyncCodeFixProvider>(
            """
            using System.IO;
            using System.Threading.Tasks;
            class C
            {
                async Task Flush(string path)
                {
                    const bool cached = true;
                    using var stream = {|E128190:new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096,
                        cached ? FileOptions.RandomAccess : FileOptions.SequentialScan)|};
                    await stream.FlushAsync();
                }
            }
            """,
            """
            using System.IO;
            using System.Threading.Tasks;
            class C
            {
                async Task Flush(string path)
                {
                    const bool cached = true;
                    using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096,
                        (cached ? FileOptions.RandomAccess : FileOptions.SequentialScan) | FileOptions.Asynchronous);
                    await stream.FlushAsync();
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }
}
