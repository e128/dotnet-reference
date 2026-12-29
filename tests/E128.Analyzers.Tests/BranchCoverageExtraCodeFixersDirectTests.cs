using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using E128.Analyzers.Performance;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed partial class BranchCoverageExtraCodeFixersDirectTests
{
    private const string CachePrelude = """
        using System;
        using System.IO;
        using System.Text.Json;
        using System.Threading.Tasks;

        sealed class Entry
        {
            public string Name { get; set; } = string.Empty;
        }

        """;

    private const string CacheStoreStart = """
        sealed class Store
        {
            private readonly string _path = "cache.json";

        """;

    [Fact]
    [Trait("Category", "CI")]
    public async Task ComparerSet_NoFix_WhenDiagnosticIsNotOnACreation()
    {
        using var run = await RunAsync<ComparerSetCollectionCodeFixProvider>(
            "class C { void M() { } }",
            "class C",
            "class ".Length,
            1,
            "E128226");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ComparerSet_NoFix_WhenCreationIsAnAssignmentValue()
    {
        const string source = """
            using System;
            using System.Collections.Generic;
            class C
            {
                void M()
                {
                    HashSet<string> set;
                    set = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var item in new[] { "a" })
                    {
                        set.Add(item);
                    }
                }
            }
            """;
        const string anchor = "new HashSet<string>(StringComparer.Ordinal)";

        using var run = await RunAsync<ComparerSetCollectionCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128226");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ComparerSet_NoFix_WhenCreationIsAFieldInitializer()
    {
        const string source = """
            using System;
            using System.Collections.Generic;
            class C
            {
                private static readonly HashSet<string> Set = new HashSet<string>(StringComparer.Ordinal);
            }
            """;
        const string anchor = "new HashSet<string>(StringComparer.Ordinal)";

        using var run = await RunAsync<ComparerSetCollectionCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128226");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ComparerSet_NoFix_WhenTheDeclarationHasMultipleVariables()
    {
        const string source = """
            using System;
            using System.Collections.Generic;
            class C
            {
                void M()
                {
                    HashSet<string> a = new HashSet<string>(StringComparer.Ordinal), b = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var item in new[] { "a" })
                    {
                        a.Add(item);
                    }
                }
            }
            """;
        const string anchor = "new HashSet<string>(StringComparer.Ordinal)";

        using var run = await RunAsync<ComparerSetCollectionCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128226");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ComparerSet_NoFix_BelowCSharp15()
    {
        const string source = """
            using System;
            using System.Collections.Generic;
            class C
            {
                void M()
                {
                    var set = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var item in new[] { "a" })
                    {
                        set.Add(item);
                    }
                }
            }
            """;
        const string anchor = "new HashSet<string>(StringComparer.Ordinal)";

        using var run = await RunAsync<ComparerSetCollectionCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128226",
            languageVersion: LanguageVersion.CSharp14);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task FileStream_OffersAFix_WhenUseAsyncIsOptionalAndOmitted()
    {
        const string source = """
            using System.Threading.Tasks;

            sealed class FileStream
            {
                public FileStream(string path, int mode, int share, bool useAsync = false) { }
                public Task ReadAsync() => Task.CompletedTask;
            }

            class C
            {
                static async Task M()
                {
                    var stream = new FileStream("p", 1, 2);
                    await stream.ReadAsync();
                }
            }
            """;
        const string anchor = "new FileStream(\"p\", 1, 2)";

        using var run = await RunAsync<FileStreamUseAsyncCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128190");

        _ = Assert.Single(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task FileStream_OffersAFix_WhenOptionsIsOptionalAndOmitted()
    {
        const string source = """
            using System.Threading.Tasks;

            enum FileOptions { None = 0, Asynchronous = 1 }

            sealed class FileStream
            {
                public FileStream(string path, int mode, FileOptions options = FileOptions.None) { }
                public Task ReadAsync() => Task.CompletedTask;
            }

            class C
            {
                static async Task M()
                {
                    var stream = new FileStream("p", 1);
                    await stream.ReadAsync();
                }
            }
            """;
        const string anchor = "new FileStream(\"p\", 1)";

        using var run = await RunAsync<FileStreamUseAsyncCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128190");

        _ = Assert.Single(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task FileStream_NoFix_WhenTheOptionsParameterIsNotANamedType()
    {
        const string source = """
            using System.Threading.Tasks;

            sealed class FileStream
            {
                public FileStream(string path, int[] options) { }
                public Task ReadAsync() => Task.CompletedTask;
            }

            class C
            {
                static async Task M()
                {
                    var stream = new FileStream("p", new[] { 1 });
                    await stream.ReadAsync();
                }
            }
            """;
        const string anchor = "new FileStream(\"p\", new[] { 1 })";

        using var run = await RunAsync<FileStreamUseAsyncCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128190");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task FileStream_NoFix_WhenTheConstructorHasNoAsynchronousSwitch()
    {
        const string source = """
            using System.Threading.Tasks;

            sealed class FileStream
            {
                public FileStream(string path, int mode) { }
                public Task ReadAsync() => Task.CompletedTask;
            }

            class C
            {
                static async Task M()
                {
                    var stream = new FileStream("p", 1);
                    await stream.ReadAsync();
                }
            }
            """;
        const string anchor = "new FileStream(\"p\", 1)";

        using var run = await RunAsync<FileStreamUseAsyncCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128190");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task FileStream_NoFix_WhenDiagnosticIsNotOnACreation()
    {
        using var run = await RunAsync<FileStreamUseAsyncCodeFixProvider>(
            "class C { void M() { } }",
            "class C",
            "class ".Length,
            1,
            "E128190");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ManualSpanSum_NoFix_WhenDiagnosticIsNotInsideALoop()
    {
        using var run = await RunAsync<ManualSpanSumCodeFixProvider>(
            "class C { void M() { } }",
            "class C",
            "class ".Length,
            1,
            "E128135");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ManualSpanSum_NoFix_WhenTheForeachLoopDoesNotMatch()
    {
        const string source = """
            class C
            {
                void M(int[] items)
                {
                    foreach (var item in items)
                    {
                    }
                }
            }
            """;
        const string anchor = "foreach (var item in items)";

        using var run = await RunAsync<ManualSpanSumCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128135");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ManualSpanSum_Fix_WhenTheMaximumAccumulatorHasNoInitializer()
    {
        const string source = """
            class C
            {
                double Max(double[] values)
                {
                    double max;
                    foreach (var value in values)
                    {
                        if (value > max)
                        {
                            max = value;
                        }
                    }
                    return max;
                }
            }
            """;
        const string anchor = "foreach (var value in values)";

        using var run = await RunAsync<ManualSpanSumCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128135");
        var changed = await run.ApplyFirstAsync(TestContext.Current.CancellationToken);
        var text = (await changed.GetTextAsync(TestContext.Current.CancellationToken)).ToString();

        Assert.Contains("TensorPrimitives.Max(values)", text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ManualSpanSum_Fix_WhenTheAverageAccumulatorHasNoInitializer()
    {
        const string source = """
            class C
            {
                float Average(float[] values)
                {
                    float avg;
                    foreach (var value in values)
                    {
                        avg += value / values.Length;
                    }
                    return avg;
                }
            }
            """;
        const string anchor = "foreach (var value in values)";

        using var run = await RunAsync<ManualSpanSumCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128135");
        var changed = await run.ApplyFirstAsync(TestContext.Current.CancellationToken);
        var text = (await changed.GetTextAsync(TestContext.Current.CancellationToken)).ToString();

        Assert.Contains("TensorPrimitives.Average(__source)", text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task PooledBuffer_Fix_WithoutCryptographicOperationsEmitsOnlyReturn()
    {
        const string source = """
            sealed class Pool
            {
                public byte[] Rent(int size) => new byte[size];
                public void Return(byte[] buffer) { }
            }

            class C
            {
                void M(Pool shared)
                {
                    var buffer = shared.Rent(32);
                    buffer[0] = 1;
                }
            }
            """;
        const string anchor = "shared.Rent(32)";

        using var run = await RunAsync<PooledBufferReturnCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128270",
            ReferenceAssemblies.NetStandard.NetStandard20);
        var changed = await run.ApplyFirstAsync(TestContext.Current.CancellationToken);
        var text = (await changed.GetTextAsync(TestContext.Current.CancellationToken)).ToString();

        Assert.Contains("shared.Return(buffer)", text, StringComparison.Ordinal);
        Assert.DoesNotContain("ZeroMemory", text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task PooledBuffer_NoFix_WhenTheRentResultIsNotAnArray()
    {
        const string source = """
            sealed class Pool
            {
                public object Rent(int size) => new object();
                public void Return(object buffer) { }
            }

            class C
            {
                void M(Pool shared)
                {
                    var buffer = shared.Rent(32);
                    buffer = new object();
                }
            }
            """;
        const string anchor = "shared.Rent(32)";

        using var run = await RunAsync<PooledBufferReturnCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128270");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task PooledBuffer_NoFix_WhenTheRentResultIsAMultiDimensionalArray()
    {
        const string source = """
            sealed class Pool
            {
                public byte[,] Rent(int size) => new byte[1, 1];
                public void Return(byte[,] buffer) { }
            }

            class C
            {
                void M(Pool shared)
                {
                    var buffer = shared.Rent(32);
                    buffer[0, 0] = 1;
                }
            }
            """;
        const string anchor = "shared.Rent(32)";

        using var run = await RunAsync<PooledBufferReturnCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128270");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task PooledBuffer_NoFix_WhenTheRentHasNoBufferName()
    {
        const string source = """
            sealed class Pool
            {
                public byte[] Rent(int size) => new byte[size];
                public static void Use(byte[] buffer) { }
            }

            class C
            {
                void M(Pool shared)
                {
                    Pool.Use(shared.Rent(32));
                }
            }
            """;
        const string anchor = "shared.Rent(32)";

        using var run = await RunAsync<PooledBufferReturnCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128270");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task AwaitTaskInUsing_NoFix_WhenExpressionIsNotAUsingResourceOrInitializer()
    {
        const string source = """
            using System;
            using System.Threading.Tasks;

            sealed class Resource : IDisposable { public void Dispose() { } }
            sealed class AsyncLock { public Task<IDisposable> EnterAsync() => Task.FromResult<IDisposable>(new Resource()); }

            class C
            {
                static void Consume(Task<IDisposable> pending) { }

                async Task M(AsyncLock gate)
                {
                    Consume(gate.EnterAsync());
                    await Task.Yield();
                }
            }
            """;
        const string anchor = "gate.EnterAsync()";

        using var run = await RunAsync<AwaitTaskInUsingExpressionCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128299");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task AwaitTaskInUsing_NoFix_WhenTheDeclarationTypeIsAnErrorType()
    {
        const string source = """
            using System;
            using System.Threading.Tasks;

            sealed class Resource : IDisposable { public void Dispose() { } }
            sealed class AsyncLock { public Task<IDisposable> EnterAsync() => Task.FromResult<IDisposable>(new Resource()); }

            class C
            {
                async Task M(AsyncLock gate)
                {
                    using MissingType releaser = gate.EnterAsync();
                    await Task.Yield();
                }
            }
            """;
        const string anchor = "gate.EnterAsync()";

        using var run = await RunAsync<AwaitTaskInUsingExpressionCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128299");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task AwaitTaskInUsing_NoFix_WhenTheExpressionIsNotATaskOfDisposable()
    {
        const string source = """
            using System;
            using System.Threading.Tasks;

            sealed class Resource : IDisposable { public void Dispose() { } }

            class C
            {
                async Task M()
                {
                    using Resource releaser = new Resource();
                    await Task.Yield();
                }
            }
            """;
        const string anchor = "new Resource()";

        using var run = await RunAsync<AwaitTaskInUsingExpressionCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128299");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task AwaitTaskInUsing_NoFix_WhenVarDeclarationIsNotInAHandledScope()
    {
        const string source = """
            using System;
            using System.Threading.Tasks;

            sealed class Resource : IDisposable { public void Dispose() { } }
            sealed class AsyncLock { public Task<IDisposable> EnterAsync() => Task.FromResult<IDisposable>(new Resource()); }

            class C
            {
                async Task M(AsyncLock gate)
                {
                    for (var pending = gate.EnterAsync(); ; )
                    {
                        break;
                    }
                    await Task.Yield();
                }
            }
            """;
        const string anchor = "gate.EnterAsync()";

        using var run = await RunAsync<AwaitTaskInUsingExpressionCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128299");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task TaskWhenAll_NoFix_WhenTheWhenAllIsNotInsideAMethod()
    {
        const string source = """
            using System.Linq;
            using System.Threading.Tasks;

            class Service
            {
                public Task GetAsync(string url) => Task.CompletedTask;
            }

            class C
            {
                private readonly string[] _urls = { "a" };
                private readonly Service _service = new();
                private readonly Task _task = Task.WhenAll(_urls.Select(async url => await _service.GetAsync(url)));
            }
            """;
        const string anchor = "Task.WhenAll(_urls.Select(async url => await _service.GetAsync(url)))";

        using var run = await RunAsync<TaskWhenAllCancellationPropagationCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128038");
        var changed = await run.ApplyFirstAsync(TestContext.Current.CancellationToken);

        Assert.Equal(run.Document.Id, changed.Id);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task TaskWhenAll_NoFix_WhenTheLambdaHasNoHttpCall()
    {
        const string source = """
            using System.Linq;
            using System.Threading;
            using System.Threading.Tasks;

            class C
            {
                static Task Local(string url) => Task.CompletedTask;

                async Task M(string[] urls, CancellationToken stopToken)
                {
                    await Task.WhenAll(urls.Select(async url => await Local(url)));
                }
            }
            """;
        const string anchor = "Task.WhenAll(urls.Select(async url => await Local(url)))";

        using var run = await RunAsync<TaskWhenAllCancellationPropagationCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128038");
        var changed = await run.ApplyFirstAsync(TestContext.Current.CancellationToken);
        var text = (await changed.GetTextAsync(TestContext.Current.CancellationToken)).ToString();

        Assert.Contains("await Local(url)", text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task TaskWhenAll_NoFix_WhenWhenAllHasNoArguments()
    {
        const string source = """
            using System.Threading;
            using System.Threading.Tasks;

            class C
            {
                async Task M(CancellationToken stopToken)
                {
                    await Task.WhenAll();
                }
            }
            """;
        const string anchor = "Task.WhenAll()";

        using var run = await RunAsync<TaskWhenAllCancellationPropagationCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128038");
        _ = await run.ApplyFirstAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task TaskWhenAll_NoFix_WhenTheArgumentIsNotASelectInvocation()
    {
        const string source = """
            using System.Collections.Generic;
            using System.Threading;
            using System.Threading.Tasks;

            class C
            {
                async Task M(CancellationToken stopToken)
                {
                    var items = new List<Task>();
                    await Task.WhenAll(items);
                }
            }
            """;
        const string anchor = "Task.WhenAll(items)";

        using var run = await RunAsync<TaskWhenAllCancellationPropagationCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128038");
        _ = await run.ApplyFirstAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task TaskWhenAll_NoFix_WhenSelectHasNoArguments()
    {
        const string source = """
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading;
            using System.Threading.Tasks;

            class C
            {
                async Task M(CancellationToken stopToken)
                {
                    var items = new List<string>();
                    await Task.WhenAll(items.Select());
                }
            }
            """;
        const string anchor = "Task.WhenAll(items.Select())";

        using var run = await RunAsync<TaskWhenAllCancellationPropagationCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128038");
        _ = await run.ApplyFirstAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<ProviderRun> RunAsync<TProvider>(
        string source,
        string anchor,
        int offset,
        int length,
        string diagnosticId,
        ReferenceAssemblies? references = null,
        LanguageVersion languageVersion = LanguageVersion.Preview)
        where TProvider : CodeFixProvider, new()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var resolved = await (references ?? ReferenceAssemblies.Net.Net100).ResolveAsync(LanguageNames.CSharp, cancellationToken);
        var workspace = new AdhocWorkspace();
        var project = workspace.AddProject("TestProject", LanguageNames.CSharp)
            .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true))
            .WithParseOptions(new CSharpParseOptions(languageVersion))
            .WithMetadataReferences(resolved);
        var document = project.AddDocument("Test.cs", SourceText.From(source));
        var tree = await document.GetSyntaxTreeAsync(cancellationToken);
        Assert.NotNull(tree);
        var anchorStart = source.IndexOf(anchor, StringComparison.Ordinal);
        Assert.True(anchorStart >= 0, "Anchor not found: " + anchor);
        var descriptor = new DiagnosticDescriptor(diagnosticId, "Probe", "Probe", "Probe", DiagnosticSeverity.Warning, true);
        var location = Location.Create(tree, new TextSpan(anchorStart + offset, length));
        var diagnostic = Diagnostic.Create(descriptor, location);
        var actions = new List<CodeAction>();
        var context = new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), cancellationToken);
        await new TProvider().RegisterCodeFixesAsync(context);
        return new ProviderRun(workspace, document, actions);
    }

    private sealed class ProviderRun : IDisposable
    {
        private readonly AdhocWorkspace _workspace;
        private readonly List<CodeAction> _actions;

        internal ProviderRun(AdhocWorkspace workspace, Document document, List<CodeAction> actions)
        {
            _workspace = workspace;
            Document = document;
            _actions = actions;
        }

        internal Document Document { get; }

        internal ReadOnlyCollection<CodeAction> Actions => _actions.AsReadOnly();

        internal async Task<Document> ApplyFirstAsync(CancellationToken cancellationToken)
        {
            var operation = (await _actions[0].GetOperationsAsync(cancellationToken))
                .OfType<ApplyChangesOperation>()
                .FirstOrDefault();
            return operation?.ChangedSolution.GetDocument(Document.Id) ?? Document;
        }

        public void Dispose()
        {
            _workspace.Dispose();
        }
    }
}
