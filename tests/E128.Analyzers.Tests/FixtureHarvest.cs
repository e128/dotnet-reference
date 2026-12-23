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

namespace E128.Analyzers.Tests;

/// <summary>
///     Harvests the C# snippets that analyzer tests and the analyzer README carry. The coexistence and
///     code fix compatibility tests share this one source of samples.
/// </summary>
internal static partial class FixtureHarvest
{
    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Preview);

    [GeneratedRegex(@"\{\|(?:E128\d{3}|#\d+|CS\d{4}):|\|\}|\[\||\|\]", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex DiagnosticMarkup { get; }

    [GeneratedRegex(@"(?ms)^```(?:csharp|cs)\s*\r?\n(?<sample>.*?)^```", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex DocumentationSamples { get; }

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

        var readme = await File.ReadAllTextAsync(
            Path.Combine(RepositoryRoot.Path, "src", "E128.Analyzers", "README.md"), cancellationToken);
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
        return Directory.GetFiles(Path.Combine(RepositoryRoot.Path, "tests", "E128.Analyzers.Tests"), "*Tests.cs");
    }
}
