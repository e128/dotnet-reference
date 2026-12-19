using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed partial class AnalyzerFixtureCoexistenceTests
{
    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Preview);

    [GeneratedRegex(@"\{\|(?:E128\d{3}|#\d+|CS\d{4}):|\|\}|\[\||\|\]", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex DiagnosticMarkup { get; }

    [GeneratedRegex(@"(?ms)^```(?:csharp|cs)\s*\r?\n(?<sample>.*?)^```", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex DocumentationSamples { get; }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Category", "CI")]
    public async Task Analyzers_CoexistOnSharedFixtureBatches(bool useNetStandardReferences)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var trusted = Assert.IsType<string>(AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"));
        IEnumerable<MetadataReference> references = useNetStandardReferences
            ? await ReferenceAssemblies.NetStandard.NetStandard20.ResolveAsync(LanguageNames.CSharp, cancellationToken)
            : trusted.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                .Select(static path => MetadataReference.CreateFromFile(path));
        var samples = await ReadSamplesAsync(cancellationToken);
        Assert.NotEmpty(samples);
        foreach (var batch in samples.Chunk(64))
        {
            var compilation = CSharpCompilation.Create("FixtureCoexistence", batch, references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));
            var diagnostics = await compilation.WithAnalyzers(AllAnalyzers.Instances)
                .GetAnalyzerDiagnosticsAsync(cancellationToken);
            Assert.DoesNotContain(diagnostics, static diagnostic => string.Equals(diagnostic.Id, "AD0001", StringComparison.Ordinal));
        }
    }

    internal static async Task<List<SyntaxTree>> ReadSamplesAsync(CancellationToken cancellationToken)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var samples = new List<SyntaxTree>();
        foreach (var path in FixtureFiles())
        {
            var text = await File.ReadAllTextAsync(path, cancellationToken);
            var syntax = CSharpSyntaxTree.ParseText(text, ParseOptions, cancellationToken: cancellationToken);
            foreach (var literal in (await syntax.GetRootAsync(cancellationToken)).DescendantNodes().OfType<LiteralExpressionSyntax>())
            {
                if (literal.Token.Kind() is not SyntaxKind.MultiLineRawStringLiteralToken || !seen.Add(literal.Token.ValueText))
                {
                    continue;
                }

                AddSample(samples, DiagnosticMarkup.Replace(literal.Token.ValueText, string.Empty), cancellationToken);
            }
        }

        var root = RepositoryRoot();
        var readme = await File.ReadAllTextAsync(
            Path.Combine(root, "src", "E128.Analyzers", "README.md"), cancellationToken);
        foreach (Match match in DocumentationSamples.Matches(readme))
        {
            AddSample(samples, match.Groups["sample"].Value, cancellationToken);
        }

        return samples;
    }

    private static void AddSample(List<SyntaxTree> samples, string sample, CancellationToken cancellationToken)
    {
        var wrapped = string.Create(CultureInfo.InvariantCulture, $"namespace Fixture{samples.Count} {{\n{sample}\n}}");
        var tree = CSharpSyntaxTree.ParseText(wrapped, ParseOptions, cancellationToken: cancellationToken);
        if (HasParseErrors(tree, cancellationToken))
        {
            return;
        }

        samples.Add(tree);
    }

    private static bool HasParseErrors(SyntaxTree tree, CancellationToken cancellationToken)
    {
        foreach (var diagnostic in tree.GetDiagnostics(cancellationToken))
        {
            if (diagnostic.Severity is DiagnosticSeverity.Error)
            {
                return true;
            }
        }

        return false;
    }

    private static string[] FixtureFiles()
    {
        return Directory.GetFiles(Path.Combine(RepositoryRoot(), "tests", "E128.Analyzers.Tests"), "*Tests.cs");
    }

    private static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "E128.Reference.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("Cannot locate E128.Reference.slnx.");
    }
}
