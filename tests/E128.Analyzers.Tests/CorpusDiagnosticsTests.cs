using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Xunit;

namespace E128.Analyzers.Tests;

/// <summary>
///     Runs every analyzer over a fixed corpus and compares the result with a
///     committed snapshot. A shared-helper change that alters many rules at once
///     shows up as a diff here, even when no per-rule test names the rule.
/// </summary>
public sealed class CorpusDiagnosticsTests
{
    private const string UpdateVariable = "UPDATE_CORPUS_SNAPSHOT";
    private const string SnapshotName = "diagnostics.expected.txt";
    private const string SolutionName = "E128.Reference.slnx";

    private static readonly string RepositoryRoot = FindRepositoryRoot();
    private static readonly string CorpusDirectory = Path.Combine(RepositoryRoot, "tests", "Corpus");
    private static readonly string SnapshotPath = Path.Combine(CorpusDirectory, SnapshotName);

    [Fact]
    [Trait("Category", "CI")]
    public async Task Corpus_ProducesTheExpectedDiagnostics()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var lines = await RunAsync(cancellationToken);
        var actual = string.Join(Environment.NewLine, lines);

        if (string.Equals(Environment.GetEnvironmentVariable(UpdateVariable), "1", StringComparison.Ordinal))
        {
            await File.WriteAllTextAsync(SnapshotPath, actual + Environment.NewLine, cancellationToken);
            return;
        }

        var expected = await ReadSnapshotAsync(cancellationToken);
        Assert.Equal(expected, actual);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Corpus_IsDeterministicAndThrowsNothing()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var first = await RunAsync(cancellationToken);
        var second = await RunAsync(cancellationToken);

        Assert.Equal(first, second);
        Assert.NotEmpty(first);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Corpus_IsStableUnderConcurrentAnalysis()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var sequential = await RunAsync(cancellationToken);
        var concurrent = await RunAsync(cancellationToken, concurrent: true);

        Assert.Equal(sequential, concurrent);
    }

    private static async Task<List<string>> RunAsync(CancellationToken cancellationToken, bool concurrent = false)
    {
        var trees = await ParseCorpusAsync(cancellationToken);

        var compilation = CSharpCompilation.Create(
            "Corpus",
            trees,
            References(),
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                allowUnsafe: true,
                nullableContextOptions: NullableContextOptions.Enable));

        var exceptions = new List<Exception>();
        var options = new CompilationWithAnalyzersOptions(
            new AnalyzerOptions([]),
            (exception, _, _) => exceptions.Add(exception),
            concurrentAnalysis: concurrent,
            logAnalyzerExecutionTime: false,
            reportSuppressedDiagnostics: false);

        var diagnostics = await compilation
            .WithAnalyzers(AllAnalyzers.Instances, options)
            .GetAnalyzerDiagnosticsAsync(cancellationToken);

        Assert.Empty(exceptions);

        return
        [
            .. diagnostics
                .Where(static diagnostic => diagnostic.Id.StartsWith("E128", StringComparison.Ordinal))
                .Select(Format)
                .Order(StringComparer.Ordinal),
        ];
    }

    private static async Task<ImmutableArray<SyntaxTree>> ParseCorpusAsync(CancellationToken cancellationToken)
    {
        var parseOptions = new CSharpParseOptions(LanguageVersion.Preview);
        var builder = ImmutableArray.CreateBuilder<SyntaxTree>();

        foreach (var file in CorpusFiles())
        {
            var text = await File.ReadAllTextAsync(file, cancellationToken);
            builder.Add(CSharpSyntaxTree.ParseText(
                text,
                parseOptions,
                path: file,
                encoding: null,
                cancellationToken: cancellationToken));
        }

        Assert.NotEmpty(builder);
        return builder.ToImmutable();
    }

    private static string[] CorpusFiles()
    {
        return
        [
            .. Directory.EnumerateFiles(CorpusDirectory, "*.cs", SearchOption.TopDirectoryOnly)
                .Where(static file => !file.EndsWith(SnapshotName, StringComparison.Ordinal))
                .Order(StringComparer.Ordinal),
        ];
    }

    private static async Task<string> ReadSnapshotAsync(CancellationToken cancellationToken)
    {
        try
        {
            var text = await File.ReadAllTextAsync(SnapshotPath, cancellationToken);
            return text.ReplaceLineEndings("\n").TrimEnd();
        }
        catch (FileNotFoundException)
        {
            Assert.Fail($"Missing corpus snapshot. Run with {UpdateVariable}=1.");
            return string.Empty;
        }
    }

    private static string Format(Diagnostic diagnostic)
    {
        var span = diagnostic.Location.GetLineSpan();
        var path = Path.GetRelativePath(RepositoryRoot, span.Path)
            .Replace(Path.DirectorySeparatorChar, '/');
        var line = (span.StartLinePosition.Line + 1).ToString(CultureInfo.InvariantCulture);
        var column = (span.StartLinePosition.Character + 1).ToString(CultureInfo.InvariantCulture);
        return path + ":" + line + ":" + column + " " + diagnostic.Id;
    }

    private static ImmutableArray<MetadataReference> References()
    {
        var trusted = (string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? string.Empty;
        var builder = ImmutableArray.CreateBuilder<MetadataReference>();

        foreach (var path in trusted.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            builder.Add(MetadataReference.CreateFromFile(path));
        }

        return builder.ToImmutable();
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, SolutionName)))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException($"Cannot find {SolutionName} above {AppContext.BaseDirectory}.");
    }
}
