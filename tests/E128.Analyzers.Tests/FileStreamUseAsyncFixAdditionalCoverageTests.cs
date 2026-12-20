using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis.CSharp;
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

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("a ?? b")]
    [InlineData("a && b")]
    [InlineData("a || b")]
    [InlineData("a ? b : c")]
    [InlineData("a = b")]
    [InlineData("() => a")]
    [InlineData("value switch { _ => a }")]
    [InlineData("value with { P = 1 }")]
    [InlineData("from item in items select item")]
    [InlineData("throw new Exception()")]
    public void NeedsParentheses_ReturnsTrueForLowPrecedenceExpressions(string text)
    {
        var expression = SyntaxFactory.ParseExpression(text);

        Assert.True(FileStreamUseAsyncCodeFixProvider.NeedsParentheses(expression), text);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("FileOptions.None")]
    [InlineData("GetOptions()")]
    [InlineData("values[0]")]
    [InlineData("(FileOptions.None)")]
    [InlineData("'x'")]
    [InlineData("new Holder()")]
    public void NeedsParentheses_ReturnsFalseForPrimaryExpressions(string text)
    {
        var expression = SyntaxFactory.ParseExpression(text);

        Assert.False(FileStreamUseAsyncCodeFixProvider.NeedsParentheses(expression), text);
    }
}
