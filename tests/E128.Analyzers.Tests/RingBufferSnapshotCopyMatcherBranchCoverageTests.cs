using System.Linq;
using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class RingBufferSnapshotCopyMatcherBranchCoverageTests
{
    private const string Declarations =
        "var items = _items;\n"
        + "        var size = items.Count;\n"
        + "        var take = Math.Clamp(count, 0, size);\n"
        + "        var result = new string[take];";

    private const string TemplateHead = """
        using System;
        using System.Collections.Generic;
        using System.Threading;

        static class MyMath
        {
            public static int Clamp(int a, int b, int c) => a;
        }

        sealed class OtherToken
        {
            public void ThrowIfCancellationRequested()
            {
            }
        }

        sealed class Holder
        {
            public int Value => 0;
        }

        class C
        {
            private readonly List<string> _items = new();
            private readonly List<string> _fieldItems = new();
            private string[] _fieldResult = [];
            private readonly int[] _arr = [0];
            private readonly OtherToken OtherToken = new();
            private readonly Holder _holder = new();
            private int _next = 0;
            private int _other = 0;
            private int _fieldIndex = 0;
            private int _take = 0;

            public int Next => 0;

            public List<string> FieldProperty { get; } = new();

            void M(ref int value)
            {
            }

            int GetNext() => 0;

            string[] GetResult() => _fieldResult;

            List<string> GetItems() => _fieldItems;

            string[] Snapshot(int count, CancellationToken cancellationToken)
            {
        """;

    private const string TemplateTail = """
            return result;
        }
        }
        """;

    private sealed class SourceOptions
    {
        public string Header { get; init; } = "var i = 0; i < take; i++";

        public string DeclarationsText { get; init; } = Declarations;

        public string Extra { get; init; } = string.Empty;

        public string IndexInit { get; init; } = "_next - 1";

        public string IndexDeclaration { get; init; } = string.Empty;

        public string AfterIndex { get; init; } = string.Empty;

        public string Cancellation { get; init; } = "cancellationToken.ThrowIfCancellationRequested();";

        public string Wrap { get; init; } = "if (index < 0)\n        {\n            index = size - 1;\n        }";

        public string Copy { get; init; } = "result[i] = items[index];";

        public string Decrement { get; init; } = "index--;";

        public string BodyExtra { get; init; } = string.Empty;
    }

    private static string Baseline(SourceOptions? options = null)
    {
        var value = options ?? new SourceOptions();
        return TemplateHead + "\n"
               + value.DeclarationsText + "\n"
               + value.Extra + "\n"
               + (value.IndexDeclaration.Length > 0
                   ? value.IndexDeclaration
                   : "var index = " + value.IndexInit + ";") + "\n"
               + value.AfterIndex + "\n"
               + "for (" + value.Header + ")\n"
               + "{\n"
               + value.Cancellation + "\n"
               + value.Wrap + "\n"
               + value.Copy + "\n"
               + value.Decrement + "\n"
               + value.BodyExtra + "\n"
               + "}\n"
               + TemplateTail;
    }

    private static async Task<RingBufferSnapshotCopyMatch?> MatchAsync(string source)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var tree = CSharpSyntaxTree.ParseText(source, cancellationToken: cancellationToken);
        var references = await ReferenceAssemblies.Net.Net100.ResolveAsync(LanguageNames.CSharp, cancellationToken);
        var compilation = CSharpCompilation.Create(
            "Probe",
            [tree],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var model = compilation.GetSemanticModel(tree);
        var root = await tree.GetRootAsync(cancellationToken);
        var loop = root.DescendantNodes().OfType<ForStatementSyntax>().Single();
        return RingBufferSnapshotCopyAnalyzer.TryMatch(loop, model, cancellationToken);
    }

    private static async Task AssertRejectsAsync(string source)
    {
        Assert.Null(await MatchAsync(source));
    }

    private static async Task AssertMatchesAsync(string source)
    {
        Assert.NotNull(await MatchAsync(source));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Matches_TheBaselineSnapshot()
    {
        return AssertMatchesAsync(Baseline());
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("; ;")]
    [InlineData("var i = 0, j = 0; i < take; i++")]
    [InlineData("var i = 0; ; i++")]
    [InlineData("var i = 0; i <= take; i++")]
    [InlineData("var i = 0; i < 3; i++")]
    [InlineData("var i = 0; i < items.Count; i++")]
    [InlineData("var i = 0; 0 < take; i++")]
    [InlineData("var i = 0; j < take; i++")]
    [InlineData("var i = start; i < take; i++")]
    [InlineData("var i = 1; i < take; i++")]
    [InlineData("var i = 0; i < take; ++i")]
    [InlineData("var i = 0; i < take; i--")]
    [InlineData("var i = 0; i < take;")]
    [InlineData("var i = 0; i < take; i++; j++")]
    [InlineData("var i = 0; i < take; i += 1")]
    [InlineData("var i = 0; i < take; j++")]
    [InlineData("var i = 0; i < take; arr[i]++")]
    public Task Rejects_WhenTheLoopHeaderDoesNotMatch(string header)
    {
        return AssertRejectsAsync(Baseline(new SourceOptions
        {
            Header = header,
            Extra = "var j = 0; var start = 0; var arr = new int[1];"
        }));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("var items = _items;\n var size = items.Count;\n var take = count;\n var result = new string[take];")]
    [InlineData("var items = _items;\n var size = items.Count;\n var take = Math.Clamp(count, 1, size);\n var result = new string[take];")]
    [InlineData("var items = _items;\n var min = 0;\n var size = items.Count;\n var take = Math.Clamp(count, min, size);\n var result = new string[take];")]
    [InlineData("var items = _items;\n var size = items.Count;\n var take = Math.Clamp(count, 0, size + 0);\n var result = new string[take];")]
    [InlineData("var items = _items;\n var size = items.Count;\n var take = Math.Min(count, size);\n var result = new string[take];")]
    [InlineData("var items = _items;\n var size = items.Count;\n var take = MyMath.Clamp(count, 0, size);\n var result = new string[take];")]
    [InlineData("var items = _items;\n var size = items.Count;\n long take = Math.Clamp(count, 0, size);\n var result = new string[take];")]
    [InlineData("var items = _items;\n var size = items.Count;\n var take = 3;\n var result = new string[take];")]
    [InlineData("var items = _items;\n var size = items.Capacity;\n var take = Math.Clamp(count, 0, size);\n var result = new string[take];")]
    [InlineData("var items = _items;\n var size = this._items.Count;\n var take = Math.Clamp(count, 0, size);\n var result = new string[take];")]
    [InlineData("var items = _items;\n var size = items.Count;\n var take = Math.Clamp(count, 0, size);\n var result = new string[count];")]
    [InlineData("var items = _items;\n var size = items.Count;\n var take = Math.Clamp(count, 0, size);\n var result = new string[take][];")]
    [InlineData("var items = _items;\n var size = items.Count;\n var take = Math.Clamp(count, 0, size);\n var result = new string[take, take];")]
    [InlineData("var items = _items;\n var size = items.Count;\n var take = Math.Clamp(count, 0, size);\n var result = new string[3];")]
    [InlineData("var items = _items;\n var size = items.Count;\n var take = Math.Clamp(count, 0, size);\n string[] result = null;\n result = new string[count];")]
    [InlineData("var items = _items;\n var size = Math.Min(count, 1);\n var take = Math.Clamp(count, 0, size);\n var result = new string[take];")]
    [InlineData("var items = _items;\n var other = new List<string>();\n var size = other.Count;\n var take = Math.Clamp(count, 0, size);\n var result = new string[take];")]
    [InlineData("var items = _items;\n int size;\n var take = Math.Clamp(count, 0, size);\n var result = new string[take];")]
    [InlineData("var items = _items;\n long size = items.Count;\n var take = Math.Clamp(count, 0, size);\n var result = new string[take];")]
    public Task Rejects_WhenTheDeclarationsDoNotMatch(string declarations)
    {
        return AssertRejectsAsync(Baseline(new SourceOptions { DeclarationsText = declarations }));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Matches_WhenTheTargetDeclarationHasNoInitializer()
    {
        return AssertMatchesAsync(Baseline(new SourceOptions
        {
            DeclarationsText =
                "var items = _items;\n"
                + "        var size = items.Count;\n"
                + "        var take = Math.Clamp(count, 0, size);\n"
                + "        string[] result;\n"
                + "        result = new string[take];"
        }));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Matches_WhenTheTargetIsAssignedAfterItsDeclaration()
    {
        return AssertMatchesAsync(Baseline(new SourceOptions
        {
            DeclarationsText =
                "var items = _items;\n"
                + "        var size = items.Count;\n"
                + "        var take = Math.Clamp(count, 0, size);\n"
                + "        string[] result = null;\n"
                + "        result = new string[take];"
        }));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("this._next - 1", true)]
    [InlineData("count - 1", false)]
    [InlineData("Next - 1", false)]
    [InlineData("GetNext() - 1", false)]
    [InlineData("_next - 2", false)]
    [InlineData("_next - count", false)]
    [InlineData("_next + 1", false)]
    [InlineData("GetNext()", false)]
    [InlineData("_holder.Value - 1", false)]
    public Task Reads_TheIndexInitializer(string indexInit, bool matches)
    {
        var source = Baseline(new SourceOptions { IndexInit = indexInit });
        return matches ? AssertMatchesAsync(source) : AssertRejectsAsync(source);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Rejects_WhenTheIndexDeclarationIsNotTheStatementBeforeTheLoop()
    {
        return AssertRejectsAsync(Baseline(new SourceOptions { AfterIndex = "var marker = 0;" }));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Rejects_WhenTheIndexDeclarationHasNoInitializer()
    {
        return AssertRejectsAsync(Baseline(new SourceOptions { IndexDeclaration = "int index;" }));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Rejects_WhenTheBoundIsWrittenAfterItsDeclaration()
    {
        return AssertRejectsAsync(Baseline(new SourceOptions { Extra = "take = 1;" }));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Rejects_WhenTheSizeIsWrittenAfterItsDeclaration()
    {
        return AssertRejectsAsync(Baseline(new SourceOptions { Extra = "size = 0;" }));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("if (index < 0) index = size - 1;", true)]
    [InlineData("if (index < 0) { index = size - 1; } else { index = 0; }", false)]
    [InlineData("if (index <= 0) { index = size - 1; }", false)]
    [InlineData("if (0 > index) { index = size - 1; }", false)]
    [InlineData("if (index < 1) { index = size - 1; }", false)]
    [InlineData("if (index < 0) { index = size - 2; }", false)]
    [InlineData("if (index < 0) { index = size + 1; }", false)]
    [InlineData("if (index < 0) { index = 4 - 1; }", false)]
    [InlineData("if (index < 0) { index++; }", false)]
    [InlineData("if (index < 0) { index -= 1; }", false)]
    [InlineData("if (index < 0) { this._fieldIndex = size - 1; }", false)]
    [InlineData("if (index < 0) { _other = size - 1; }", false)]
    [InlineData("if (index < 0) { index = count - 1; }", false)]
    [InlineData("if (_fieldIndex < 0) { _fieldIndex = size - 1; }", false)]
    [InlineData("if (index < 0) ;", false)]
    public Task Reads_TheWrapStatement(string wrap, bool matches)
    {
        var source = Baseline(new SourceOptions { Wrap = wrap });
        return matches ? AssertMatchesAsync(source) : AssertRejectsAsync(source);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("result[i] = items[index];", true)]
    [InlineData("result[0] = items[index];", false)]
    [InlineData("result[i] = items[0];", false)]
    [InlineData("items[i] = result[index];", false)]
    [InlineData("var x = items[index];", false)]
    [InlineData("result[i] += items[index];", false)]
    [InlineData("GetResult()[i] = items[index];", false)]
    [InlineData("result[i] = GetItems()[index];", false)]
    [InlineData("result[0, 0] = items[index];", false)]
    [InlineData("_fieldResult[i] = items[index];", false)]
    [InlineData("result[i] = _fieldItems[index];", false)]
    public Task Reads_TheCopyStatement(string copy, bool matches)
    {
        var source = Baseline(new SourceOptions { Copy = copy });
        return matches ? AssertMatchesAsync(source) : AssertRejectsAsync(source);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Matches_WhenTheSourceIsAField()
    {
        return AssertMatchesAsync(Baseline(new SourceOptions
        {
            DeclarationsText =
                "var size = _fieldItems.Count;\n"
                + "        var take = Math.Clamp(count, 0, size);\n"
                + "        var result = new string[take];",
            Copy = "result[i] = _fieldItems[index];"
        }));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Rejects_WhenTheSourceIsAProperty()
    {
        return AssertRejectsAsync(Baseline(new SourceOptions
        {
            DeclarationsText =
                "var size = FieldProperty.Count;\n"
                + "        var take = Math.Clamp(count, 0, size);\n"
                + "        var result = new string[take];",
            Copy = "result[i] = FieldProperty[index];"
        }));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Rejects_WhenTheSourceAndTargetElementTypesDiffer()
    {
        return AssertRejectsAsync(Baseline(new SourceOptions
        {
            DeclarationsText =
                "var items = new List<int>();\n"
                + "        var size = items.Count;\n"
                + "        var take = Math.Clamp(count, 0, size);\n"
                + "        var result = new object[take];"
        }));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Rejects_WhenTheSourceDeclarationHasNoInitializer()
    {
        return AssertRejectsAsync(Baseline(new SourceOptions
        {
            DeclarationsText =
                "List<string> items;\n"
                + "        items = _items;\n"
                + "        var size = items.Count;\n"
                + "        var take = Math.Clamp(count, 0, size);\n"
                + "        var result = new string[take];"
        }));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Rejects_WhenTheSourceIsWrittenAfterItsDeclaration()
    {
        return AssertRejectsAsync(Baseline(new SourceOptions { Extra = "items = new List<string>();" }));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("index--;", true)]
    [InlineData("--index;", true)]
    [InlineData("index -= 1;", true)]
    [InlineData("index -= 2;", false)]
    [InlineData("index += 1;", false)]
    [InlineData("index = index - 1;", false)]
    [InlineData("_other--;", false)]
    [InlineData("index++;", false)]
    [InlineData("cancellationToken.ThrowIfCancellationRequested();", false)]
    [InlineData("{ index--; }", false)]
    public Task Reads_TheDecrementStatement(string decrement, bool matches)
    {
        var source = Baseline(new SourceOptions { Decrement = decrement });
        return matches ? AssertMatchesAsync(source) : AssertRejectsAsync(source);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("cancellationToken.ThrowIfCancellationRequested();", true)]
    [InlineData("if (true) { }", false)]
    [InlineData("Missing();", false)]
    [InlineData("cancellationToken.GetType();", false)]
    [InlineData("OtherToken.ThrowIfCancellationRequested();", false)]
    public Task Reads_TheCancellationStatement(string cancellation, bool matches)
    {
        var source = Baseline(new SourceOptions { Cancellation = cancellation });
        return matches ? AssertMatchesAsync(source) : AssertRejectsAsync(source);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Rejects_WhenTheLoopBodyHasAnotherStatement()
    {
        return AssertRejectsAsync(Baseline(new SourceOptions { BodyExtra = "_ = i;" }));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Rejects_WhenTheLoopBodyHasTooFewStatements()
    {
        return AssertRejectsAsync(Baseline(new SourceOptions { Decrement = string.Empty }));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("take = 1; \n        ++take; \n        take++;")]
    [InlineData("--take; \n        take--;")]
    [InlineData("M(ref take);")]
    public Task Rejects_WhenAWriteAppearsBetweenTheDeclarationAndTheLoop(string extra)
    {
        return AssertRejectsAsync(Baseline(new SourceOptions { Extra = extra }));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("++_other; \n        _other++;")]
    [InlineData("_other = 1; \n        _arr[0] = 1;")]
    [InlineData("M(ref _other);")]
    [InlineData("_fieldResult = [];")]
    public Task Matches_WhenTheWriteTargetsAnotherSymbol(string extra)
    {
        return AssertMatchesAsync(Baseline(new SourceOptions { Extra = extra }));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Rejects_WhenTheTargetIsWrittenAfterItsInitialization()
    {
        return AssertRejectsAsync(Baseline(new SourceOptions { Extra = "result = null;" }));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Rejects_WhenTheLoopIsNotInsideABlock()
    {
        const string source = """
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

                    if (count > 0)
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

        return AssertRejectsAsync(source);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Rejects_WhenTheLoopBodyIsNotABlock()
    {
        const string source = """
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

                    for (var i = 0; i < take; i++)
                        cancellationToken.ThrowIfCancellationRequested();

                    return result;
                }
            }
            """;

        return AssertRejectsAsync(source);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Rejects_WhenTheDeclarationsSitInAnOuterBlock()
    {
        const string source = """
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
                    string[] result = [];

                    {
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
                    }

                    return result;
                }
            }
            """;

        return AssertRejectsAsync(source);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Rejects_WhenTheSizeDeclarationSitsInAnOuterBlock()
    {
        const string source = """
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

                    {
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
            }
            """;

        return AssertRejectsAsync(source);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Rejects_WhenTheSourceDeclarationSitsInAnOuterBlock()
    {
        const string source = """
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

                    {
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
            }
            """;

        return AssertRejectsAsync(source);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Rejects_WhenTheIndexDeclarationSitsInAnOuterBlock()
    {
        const string source = """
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
                    }

                    return result;
                }
            }
            """;

        return AssertRejectsAsync(source);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Rejects_WhenTheBoundDeclarationSitsInAnOuterBlock()
    {
        const string source = """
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

                    {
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
            }
            """;

        return AssertRejectsAsync(source);
    }
}
