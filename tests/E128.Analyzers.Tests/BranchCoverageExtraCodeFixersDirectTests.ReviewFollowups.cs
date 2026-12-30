using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading.Tasks;
using E128.Analyzers.Design;
using E128.Analyzers.FileSystem;
using E128.Analyzers.Performance;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed partial class BranchCoverageExtraCodeFixersDirectTests
{
    [Theory]
    [Trait("Category", "CI")]
    [InlineData("value")]
    [InlineData("Copy(value)")]
    [InlineData("value.ToCharArray()")]
    public Task ToCharArray_DeclinesWhenTheAnchorCannotBeRewritten(string expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        return AssertToCharArrayDeclinesAsync(expression);
    }

    private static async Task AssertToCharArrayDeclinesAsync(string expression)
    {
        var source = $$"""
            class C
            {
                static object Copy(string text) => text;
                object Read(string value) => {{expression}};
            }
            """;
        var anchor = "=> " + expression;
        using var run = await RunAsync<ToCharArrayCodeFixProvider>(source, anchor, "=> ".Length, expression.Length, "E128212");

        Assert.Empty(run.Actions);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("pool", "pool")]
    [InlineData("pool.Return()", "pool.Return()")]
    [InlineData("if (ready) pool.Return(buffer);", "pool.Return(buffer)")]
    [InlineData("pool.Return(owner.Buffer);", "pool.Return(owner.Buffer)")]
    public Task PooledBufferZeroing_DeclinesWhenTheReturnIsNotASafeInsertionPoint(string statement, string anchor)
    {
        ArgumentNullException.ThrowIfNull(anchor);
        return AssertPooledBufferZeroingDeclinesAsync(statement, anchor);
    }

    private static async Task AssertPooledBufferZeroingDeclinesAsync(string statement, string anchor)
    {
        var source = $$"""
            using System.Buffers;
            class C
            {
                public byte[] Buffer { get; } = new byte[32];
                void Cleanup(ArrayPool<byte> pool, byte[] buffer, C owner, bool ready)
                {
                    try { }
                    finally { {{statement}}; }
                }
            }
            """;
        var exactAnchor = "{ " + statement;
        var offset = exactAnchor.IndexOf(anchor, StringComparison.Ordinal);
        using var run = await RunAsync<PooledBufferZeroingCodeFixProvider>(source, exactAnchor, offset, anchor.Length, "E128110");

        Assert.Empty(run.Actions);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("First()")]
    [InlineData("items.First()")]
    [InlineData("Sort(items).First()")]
    [InlineData("items.Length")]
    [InlineData("items.OrderBy(x => x, Comparer<int>.Default).First()")]
    [InlineData("items.OrderBy(x => (int?)x).First()")]
    [InlineData("items.OrderBy(1).First()")]
    public Task OrderByFirst_DeclinesWhenTheDiagnosticCannotBeRewritten(string expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        return AssertOrderByFirstDeclinesAsync(expression);
    }

    private static async Task AssertOrderByFirstDeclinesAsync(string expression)
    {
        var source = $$"""
            using System.Collections.Generic;
            using System.Linq;
            class C
            {
                static int First() => 0;
                static int[] Sort(int[] values) => values;
                int Read(int[] items) => {{expression}};
            }
            """;

        using var run = await RunAsync<OrderByFirstCodeFixProvider>(source, expression, 0, expression.Length, "E128009");
        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task OrderByFirst_DeclinesIfMinByResolvesToAnInstanceMethod()
    {
        const string expression = "items.OrderBy(x => x).First()";
        const string source = """
            using System;
            using System.Collections.Generic;
            using System.Linq;
            class Items : List<int>
            {
                public int MinBy(Func<int, int> selector) => -1;
            }
            class C { int Read(Items items) => items.OrderBy(x => x).First(); }
            """;

        using var run = await RunAsync<OrderByFirstCodeFixProvider>(source, expression, 0, expression.Length, "E128009");
        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task AsyncVoid_DeclinesADiagnosticOutsideAMethod()
    {
        const string source = "class C { int field; }";
        using var run = await RunAsync<AsyncVoidCodeFixProvider>(source, "field", 0, "field".Length, "E128007");
        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void AsyncVoid_CannotRetypeWithoutASemanticModel()
    {
        var method = (MethodDeclarationSyntax)SyntaxFactory.ParseMemberDeclaration("async void M() { }")!;
        Assert.False(AsyncVoidCodeFixProvider.CanRetype(null, method, TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task FileSystemPath_OffersFixWhenTheMethodHasNoSymbol()
    {
        const string anchor = "string path";
        const string source = "namespace N { void M(string path) { } }";
        var properties = ImmutableDictionary<string, string?>.Empty.Add("SuggestedType", "Ambiguous");
        using var run = await RunWithPropertiesAsync<FileSystemPathCodeFixProvider>(source, anchor, 0, anchor.Length, properties);
        Assert.Equal(2, run.Actions.Count);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("class C { int M() => GetAwaiter(); int GetAwaiter() => 0; }", "GetAwaiter()", 0, 10)]
    [InlineData("class C { int M() => GetAwaiter; int GetAwaiter = 0; }", "GetAwaiter;", 0, 10)]
    [InlineData("class C { int M(C c) => c.GetAwaiter; int GetAwaiter = 0; }", "c.GetAwaiter", 2, 10)]
    [InlineData("class C { int M(C c) => c.GetAwaiter(); int GetAwaiter() => 0; }", "c.GetAwaiter()", 2, 10)]
    [InlineData("class C { int M(C c) => c.GetAwaiter().GetResult; C GetAwaiter() => this; int GetResult = 0; }", "c.GetAwaiter()", 2, 10)]
    public Task SyncOverAsync_DeclinesAnIncompleteAwaiterChain(string source, string anchor, int offset, int length)
    {
        ArgumentNullException.ThrowIfNull(source);
        return AssertSyncOverAsyncDeclinesAsync(source, anchor, offset, length);
    }

    private static async Task AssertSyncOverAsyncDeclinesAsync(string source, string anchor, int offset, int length)
    {
        using var run = await RunAsync<SyncOverAsyncCodeFixProvider>(source, anchor, offset, length, "E128008");
        Assert.Empty(run.Actions);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("class C { void M(string path) { } }", "string path", 0, 11, null)]
    [InlineData("class C { void M(string path) { } }", "string path", 0, 11, "")]
    [InlineData("class C { int path; }", "path", 0, 4, "Ambiguous")]
    [InlineData("abstract class B { public abstract void M(string path); } class C : B { public override void M(string value) { } }", "string value", 0, 12, "Ambiguous")]
    [InlineData("interface I { void M(string path); } class C : I { void I.M(string value) { } }", "string value", 0, 12, "Ambiguous")]
    [InlineData("interface I { void M(string path); } class C : I { public void M(string value) { } }", "string value", 0, 12, "Ambiguous")]
    public Task FileSystemPath_DeclinesWhenDiagnosticContextDoesNotPermitAChange(
        string source, string anchor, int offset, int length, string? suggested)
    {
        ArgumentNullException.ThrowIfNull(source);
        return AssertFileSystemPathDeclinesAsync(source, anchor, offset, length, SuggestedTypeProperties(suggested));
    }

    private static ImmutableDictionary<string, string?> SuggestedTypeProperties(string? suggested)
    {
        return suggested is null
            ? []
            : ImmutableDictionary<string, string?>.Empty.Add("SuggestedType", suggested.Length is 0 ? null : suggested);
    }

    private static async Task AssertFileSystemPathDeclinesAsync(
        string source, string anchor, int offset, int length, ImmutableDictionary<string, string?> properties)
    {
        using var run = await RunWithPropertiesAsync<FileSystemPathCodeFixProvider>(source, anchor, offset, length, properties);
        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task FileSystemPath_OffersBothTypesForAnAmbiguousConstructorParameter()
    {
        const string anchor = "string path";
        const string source = "class C { public C(string path) { } }";
        var properties = ImmutableDictionary<string, string?>.Empty.Add("SuggestedType", "Ambiguous");
        using var run = await RunWithPropertiesAsync<FileSystemPathCodeFixProvider>(source, anchor, 0, anchor.Length, properties);
        Assert.Collection(
            run.Actions,
            static action => Assert.Equal("Change type to FileInfo", action.Title),
            static action => Assert.Equal("Change type to DirectoryInfo", action.Title));
    }

    private static async Task<ProviderRun> RunWithPropertiesAsync<TProvider>(
        string source,
        string anchor,
        int offset,
        int length,
        ImmutableDictionary<string, string?> properties)
        where TProvider : CodeFixProvider, new()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var resolved = await ReferenceAssemblies.Net.Net100.ResolveAsync(LanguageNames.CSharp, cancellationToken);
        var workspace = new AdhocWorkspace();
        var project = workspace.AddProject("TestProject", LanguageNames.CSharp)
            .WithParseOptions(new CSharpParseOptions(LanguageVersion.Preview))
            .WithMetadataReferences(resolved);
        var document = project.AddDocument("Test.cs", SourceText.From(source));
        var tree = await document.GetSyntaxTreeAsync(cancellationToken);
        Assert.NotNull(tree);
        var anchorStart = source.IndexOf(anchor, StringComparison.Ordinal);
        Assert.True(anchorStart >= 0, "Anchor not found: " + anchor);
        var descriptor = new DiagnosticDescriptor("E128001", "Probe", "Probe", "Probe", DiagnosticSeverity.Warning, true);
        var location = Location.Create(tree, new TextSpan(anchorStart + offset, length));
        var diagnostic = Diagnostic.Create(descriptor, location, properties);
        var actions = new List<CodeAction>();
        var context = new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), cancellationToken);
        await new TProvider().RegisterCodeFixesAsync(context);
        return new ProviderRun(workspace, document, actions);
    }
}
