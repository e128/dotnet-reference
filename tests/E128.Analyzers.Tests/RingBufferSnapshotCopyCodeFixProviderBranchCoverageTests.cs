using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class RingBufferSnapshotCopyCodeFixProviderBranchCoverageTests
{
    private static readonly DiagnosticDescriptor Descriptor = new(
        RingBufferSnapshotCopyAnalyzer.DiagnosticId,
        "Ring buffer snapshot copy",
        "Ring buffer snapshot copy",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true);

    private const string LoopSource = """
        using System;
        using System.Collections.Generic;
        using System.Threading;

        class C
        {
            private readonly List<string> _items = new();
            private int _next;

            string[] Snapshot(int count, CancellationToken cancellationToken)
            {
                var items = _items;
                var size = items.Count;
                var take = Math.Clamp(count, 0, size);
                var result = new string[take];
                var index = _next - 1;

                for (var i = 0; i < take; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (index < 0)
                    {
                        index = size - 1;
                    }

                    result[i] = items[index];
                    index--;
                }

                return result;
            }
        }
        """;

    private static async Task<string[]> OfferedTitlesAsync(string source, string anchor, int offset, int length)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var references = await ReferenceAssemblies.Net.Net100.ResolveAsync(LanguageNames.CSharp, cancellationToken);

        using var workspace = new AdhocWorkspace();
        var project = workspace.AddProject("TestProject", LanguageNames.CSharp)
            .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            .WithMetadataReferences(references);
        var document = project.AddDocument("Test.cs", SourceText.From(source));

        var tree = await document.GetSyntaxTreeAsync(cancellationToken);
        Assert.NotNull(tree);

        var start = source.IndexOf(anchor, StringComparison.Ordinal) + offset;
        var diagnostic = Diagnostic.Create(Descriptor, Location.Create(tree, new TextSpan(start, length)));

        var actions = new List<CodeAction>();
        var context = new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), cancellationToken);
        await new RingBufferSnapshotCopyCodeFixProvider().RegisterCodeFixesAsync(context);

        return [.. actions.ConvertAll(static action => action.Title)];
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenTheDiagnosticDoesNotPointAtALoop()
    {
        var titles = await OfferedTitlesAsync(LoopSource, "var take", 0, 3);

        Assert.Empty(titles);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenTheLoopDoesNotMatchTheRingPattern()
    {
        const string nonMatchingSource = """
            class C
            {
                private int _next;

                void M()
                {
                    for (var i = 0; i < _next; i++)
                    {
                        _ = i;
                    }
                }
            }
            """;

        var titles = await OfferedTitlesAsync(nonMatchingSource, "for (", 0, "for".Length);

        Assert.Empty(titles);
    }

    private const string OneLineSource =
        "using System; using System.Collections.Generic; using System.Threading; class C { private readonly List<string> _items = new(); private int _next = 0; string[] Snapshot(int count, CancellationToken cancellationToken) { var items = _items; var size = items.Count; var take = Math.Clamp(count, 0, size); var result = new string[take]; var index = _next - 1; {|E128458:for (var i = 0; i < take; i++) { cancellationToken.ThrowIfCancellationRequested(); if (index < 0) { index = size - 1; } result[i] = items[index]; index--; }|} return result; } }";

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_UsesALineFeed_WhenTheLoopCarriesNoLineBreak()
    {
        return CodeFixTestRunner.RunAsync<RingBufferSnapshotCopyAnalyzer, RingBufferSnapshotCopyCodeFixProvider>(
            OneLineSource,
            OneLineSource.Replace(
                "{|E128458:for (var i = 0; i < take; i++) { cancellationToken.ThrowIfCancellationRequested(); if (index < 0) { index = size - 1; } result[i] = items[index]; index--; }|}",
                "if (take > 0 && !cancellationToken.CanBeCanceled && items is not null && size == items.Count && take <= size && index < size && result is not null && result.Length == take)\n{\n    var start = (index < 0 ? size : index + 1) - take;\n    if (start >= 0)\n    {\n        items.CopyTo(start, result, 0, take);\n    }\n    else\n    {\n        start += size;\n        var first = size - start;\n        items.CopyTo(start, result, 0, first);\n        items.CopyTo(0, result, first, take - first);\n    }\n    Array.Reverse(result);\n}\nelse\n{\n    for (var i = 0; i < take; i++) { cancellationToken.ThrowIfCancellationRequested(); if (index < 0) { index = size - 1; } result[i] = items[index]; index--; }\n}",
                StringComparison.Ordinal),
            options: CodeFixTestRunner.StrictWarnings);
    }

    private const string LeadingLineBreakSource =
        """
        using System;
        using System.Collections.Generic;
        using System.Threading;

        class C
        {
            private readonly List<string> _items = new();
            private int _next = 0;

            string[] Snapshot(int count, CancellationToken cancellationToken)
            {
                var items = _items;
                var size = items.Count;
                var take = Math.Clamp(count, 0, size);
                var result = new string[take];
                var index = _next - 1;

        {|E128458:for (var i = 0; i < take; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (index < 0)
            {
                index = size - 1;
            }

            result[i] = items[index];
            index--;
        }|} return result;
            }
        }
        """;

    private const string LeadingLineBreakFixed =
        """
        using System;
        using System.Collections.Generic;
        using System.Threading;

        class C
        {
            private readonly List<string> _items = new();
            private int _next = 0;

            string[] Snapshot(int count, CancellationToken cancellationToken)
            {
                var items = _items;
                var size = items.Count;
                var take = Math.Clamp(count, 0, size);
                var result = new string[take];
                var index = _next - 1;

        if (take > 0 && !cancellationToken.CanBeCanceled && items is not null && size == items.Count && take <= size && index < size && result is not null && result.Length == take)
        {
            var start = (index < 0 ? size : index + 1) - take;
            if (start >= 0)
            {
                items.CopyTo(start, result, 0, take);
            }
            else
            {
                start += size;
                var first = size - start;
                items.CopyTo(start, result, 0, first);
                items.CopyTo(0, result, first, take - first);
            }
            Array.Reverse(result);
        }
        else
        {
            for (var i = 0; i < take; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (index < 0)
                {
                    index = size - 1;
                }

                result[i] = items[index];
                index--;
            }
        } return result;
            }
        }
        """;

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_UsesTheLeadingLineBreak_WhenTheLoopTrailingTriviaHasNone()
    {
        return CodeFixTestRunner.RunAsync<RingBufferSnapshotCopyAnalyzer, RingBufferSnapshotCopyCodeFixProvider>(
            LeadingLineBreakSource,
            LeadingLineBreakFixed,
            options: CodeFixTestRunner.StrictWarnings);
    }

    private const string IndentedFallbackSource =
        """
        using System;
        using System.Collections.Generic;
        using System.Threading;

        class C
        {
            private readonly List<string> _items = new();
            private int _next = 0;

            string[] Snapshot(int count, CancellationToken cancellationToken)
            {
                var items = _items;
                var size = items.Count;
                var take = Math.Clamp(count, 0, size);
                var result = new string[take];
                var index = _next - 1;
                {|E128458:for (var i = 0; i < take; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (index < 0)
                    {
                        index = size - 1;
                    }

                    result[i] = items[index];
                    index--;
                }|} return result;
            }
        }
        """;

    private const string IndentedFallbackFixed =
        """
        using System;
        using System.Collections.Generic;
        using System.Threading;

        class C
        {
            private readonly List<string> _items = new();
            private int _next = 0;

            string[] Snapshot(int count, CancellationToken cancellationToken)
            {
                var items = _items;
                var size = items.Count;
                var take = Math.Clamp(count, 0, size);
                var result = new string[take];
                var index = _next - 1;
                if (take > 0 && !cancellationToken.CanBeCanceled && items is not null && size == items.Count && take <= size && index < size && result is not null && result.Length == take)
                {
                    var start = (index < 0 ? size : index + 1) - take;
                    if (start >= 0)
                    {
                        items.CopyTo(start, result, 0, take);
                    }
                    else
                    {
                        start += size;
                        var first = size - start;
                        items.CopyTo(start, result, 0, first);
                        items.CopyTo(0, result, first, take - first);
                    }
                    Array.Reverse(result);
                }
                else
                {
                    for (var i = 0; i < take; i++)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        if (index < 0)
                        {
                            index = size - 1;
                        }

                        result[i] = items[index];
                        index--;
                    }
                } return result;
            }
        }
        """;

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_UsesTheIndentation_WhenBothTriviaListsLackALineBreak()
    {
        return CodeFixTestRunner.RunAsync<RingBufferSnapshotCopyAnalyzer, RingBufferSnapshotCopyCodeFixProvider>(
            IndentedFallbackSource,
            IndentedFallbackFixed,
            options: CodeFixTestRunner.StrictWarnings);
    }
}
