using System.Threading;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ThreadingRuleConfigParsingTests
{
    private const string Topic = ThreadingRuleConfig.MainThreadAssertingMethods;

    private const string TopicFile = "vs-threading." + Topic + ".txt";

    private const string Source = """
                                  namespace Lib { public class Plain { } public class Box<T> { } public class Box { } }
                                  public class Top { }
                                  namespace Other { public class Top { } }
                                  """;

    private static readonly CSharpCompilation Compilation = CSharpCompilation.Create(
        "ThreadingFixture",
        [CSharpSyntaxTree.ParseText(Source, cancellationToken: TestContext.Current.CancellationToken)],
        [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)]);

    [Fact]
    [Trait("Category", "CI")]
    public void Read_IgnoresFilesThatAreNotTopicTextFilesOrCannotBeRead()
    {
        var config = Read(
            new ListFile(TopicFile, null),
            new ListFile("vs-threading." + Topic + ".md", "[Lib.Plain]::Run"),
            new ListFile("vs-threading.Other.txt", "[Lib.Plain]::Run"),
            new ListFile("vs-threading." + Topic + "X.txt", "[Lib.Plain]::Run"),
            new ListFile("notes.txt", "[Lib.Plain]::Run"));

        Assert.False(config.Contains(Type("Lib.Plain"), "Run"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Read_AcceptsSuffixedTopicFilesWithAnyExtensionCase()
    {
        var config = Read(new ListFile("/repo/VS-Threading." + Topic + ".Team.TXT", "[Lib.Plain]::Run"));

        Assert.True(config.Contains(Type("Lib.Plain"), "Run"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Read_SkipsMalformedLinesAndTrimsValidOnes()
    {
        var config = Read(new ListFile(TopicFile, string.Join(
            "\n",
            string.Empty,
            "# comment",
            "Lib.Plain::Run",
            "[]::Run",
            "[Lib.Plain]:Run",
            "[ ]::Run",
            "[Lib.Plain]::   ",
            "   [Lib.Plain]::Valid   ")));

        Assert.True(config.Contains(Type("Lib.Plain"), "Valid"));
        Assert.False(config.Contains(Type("Lib.Plain"), "Run"));
        Assert.False(config.Contains(Type("Lib.Plain"), string.Empty));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Contains_MatchesNamespaceTypeAndMethodTogether()
    {
        var config = Read(new ListFile(TopicFile, "[Lib.Plain]::Run\n[Top]::Go\n[Missing.Plain]::Run"));

        Assert.True(config.Contains(Type("Lib.Plain"), "Run"));
        Assert.False(config.Contains(Type("Lib.Plain"), "Go"));
        Assert.True(config.Contains(Type("Top"), "Go"));
        Assert.False(config.Contains(Type("Other.Top"), "Go"));
        Assert.False(config.Contains(Type("Lib.Box`1"), "Run"));
        Assert.False(config.Contains(Compilation.CreateArrayTypeSymbol(Type("Top")), "Go"));
        Assert.False(config.Contains(null, "Go"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Contains_TreatsBacktickEntriesAsExactMetadataNamesForTheWholeFile()
    {
        var config = Read(
            new ListFile(TopicFile, "[Lib.Box`1]::Exact\n[Lib.Plain]::Walk"),
            new ListFile("vs-threading." + Topic + ".Loose.txt", "[Lib.Box]::Loose"));

        Assert.True(config.Contains(Type("Lib.Box`1"), "Exact"));
        Assert.False(config.Contains(Type("Lib.Box"), "Exact"));
        Assert.True(config.Contains(Type("Lib.Plain"), "Walk"));
        Assert.True(config.Contains(Type("Lib.Box`1"), "Loose"));
        Assert.True(config.Contains(Type("Lib.Box"), "Loose"));
    }

    private static INamedTypeSymbol Type(string metadataName)
    {
        return Assert.IsType<INamedTypeSymbol>(Compilation.GetTypeByMetadataName(metadataName), exactMatch: false);
    }

    private static ThreadingRuleConfig Read(params ListFile[] files)
    {
        return ThreadingRuleConfig.Read(new AnalyzerOptions([.. files]), Topic, TestContext.Current.CancellationToken);
    }

    private sealed class ListFile : AdditionalText
    {
        private readonly SourceText? _text;

        internal ListFile(string path, string? content)
        {
            Path = path;
            _text = content is null ? null : SourceText.From(content);
        }

        public override string Path { get; }

        public override SourceText? GetText(CancellationToken cancellationToken = default)
        {
            return _text;
        }
    }
}
