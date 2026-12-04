using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class FileStreamUseAsyncCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<FileStreamWithoutUseAsyncAnalyzer, FileStreamUseAsyncCodeFixProvider>(source, fixedCode);
    }

    private static Task VerifyNoFixAsync(string source)
    {
        return CodeFixTestRunner.NoFixAsync<FileStreamWithoutUseAsyncAnalyzer, FileStreamUseAsyncCodeFixProvider>(source);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FalseLiteral_FlipsToTrue()
    {
        return VerifyFixAsync(
            """
            using System.IO;
            using System.Threading.Tasks;
            class C
            {
                static async Task M(string path)
                {
                    var buffer = new byte[16];
                    var stream = {|E128190:new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, false)|};
                    await stream.ReadAsync(buffer);
                }
            }
            """,
            """
            using System.IO;
            using System.Threading.Tasks;
            class C
            {
                static async Task M(string path)
                {
                    var buffer = new byte[16];
                    var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, true);
                    await stream.ReadAsync(buffer);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NamedFalseLiteral_FlipsToTrue()
    {
        return VerifyFixAsync(
            """
            using System.IO;
            using System.Threading.Tasks;
            class C
            {
                static async Task M(string path)
                {
                    var buffer = new byte[16];
                    var stream = {|E128190:new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: false)|};
                    await stream.ReadAsync(buffer);
                }
            }
            """,
            """
            using System.IO;
            using System.Threading.Tasks;
            class C
            {
                static async Task M(string path)
                {
                    var buffer = new byte[16];
                    var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true);
                    await stream.ReadAsync(buffer);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task OptionsArgument_GainsTheAsynchronousBit()
    {
        return VerifyFixAsync(
            """
            using System.IO;
            using System.Threading.Tasks;
            class C
            {
                static async Task M(string path)
                {
                    var buffer = new byte[16];
                    var stream = {|E128190:new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.None)|};
                    await stream.ReadAsync(buffer);
                }
            }
            """,
            """
            using System.IO;
            using System.Threading.Tasks;
            class C
            {
                static async Task M(string path)
                {
                    var buffer = new byte[16];
                    var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.None | FileOptions.Asynchronous);
                    await stream.ReadAsync(buffer);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AwaitUsing_TriggersTheLiteralFlip()
    {
        return VerifyFixAsync(
            """
            using System.IO;
            using System.Threading.Tasks;
            class C
            {
                static async Task M(string path)
                {
                    var buffer = new byte[16];
                    await using var stream = {|E128190:new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, false)|};
                    stream.Read(buffer, 0, buffer.Length);
                }
            }
            """,
            """
            using System.IO;
            using System.Threading.Tasks;
            class C
            {
                static async Task M(string path)
                {
                    var buffer = new byte[16];
                    await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, true);
                    stream.Read(buffer, 0, buffer.Length);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TwoCreations_FixAllFlipsBoth()
    {
        return VerifyFixAsync(
            """
            using System.IO;
            using System.Threading.Tasks;
            class C
            {
                static async Task M(string path)
                {
                    var buffer = new byte[16];
                    var stream = {|E128190:new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, false)|};
                    var other = {|E128190:new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 4096, false)|};
                    await stream.ReadAsync(buffer);
                    await other.WriteAsync(buffer);
                }
            }
            """,
            """
            using System.IO;
            using System.Threading.Tasks;
            class C
            {
                static async Task M(string path)
                {
                    var buffer = new byte[16];
                    var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, true);
                    var other = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 4096, true);
                    await stream.ReadAsync(buffer);
                    await other.WriteAsync(buffer);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheStreamIsOnlyUsedSynchronously()
    {
        return VerifyNoFixAsync(
            """
            using System.IO;
            class C
            {
                void M(string path)
                {
                    var buffer = new byte[16];
                    var stream = {|E128190:new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, false)|};
                    stream.Read(buffer, 0, buffer.Length);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheStreamIsStoredInAField()
    {
        return VerifyNoFixAsync(
            """
            using System.IO;
            using System.Threading.Tasks;
            class C
            {
                private FileStream _stream = null;

                static async Task M(string path)
                {
                    var c = new C();
                    c._stream = {|E128190:new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, false)|};
                    await c._stream.ReadAsync(new byte[16]);
                }
            }
            """);
    }
}
