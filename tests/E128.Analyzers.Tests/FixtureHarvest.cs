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

    /// <summary>
    ///     The snippet parses only as top-level statements, not inside a namespace block.
    /// </summary>
    internal const string FileScopeOnly = "file-scope-only";

    /// <summary>
    ///     The snippet does not parse as a compilation unit at all.
    /// </summary>
    internal const string Fragment = "fragment";

    internal static async Task<IReadOnlyList<SyntaxTree>> ReadSamplesAsync(CancellationToken cancellationToken)
    {
        return (await ReadAsync(cancellationToken)).Samples;
    }

    internal static async Task<Result> ReadAsync(CancellationToken cancellationToken)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var samples = new List<SyntaxTree>();
        var omissions = new List<Omission>();
        foreach (var path in FixtureFiles())
        {
            var text = await File.ReadAllTextAsync(path, cancellationToken);
            var syntax = CSharpSyntaxTree.ParseText(text, ParseOptions, cancellationToken: cancellationToken);
            var relative = Path.GetRelativePath(RepositoryRoot.Path, path).Replace('\\', '/');
            foreach (var literal in (await syntax.GetRootAsync(cancellationToken)).DescendantNodes().OfType<LiteralExpressionSyntax>())
            {
                if (literal.Token.Kind() is not SyntaxKind.MultiLineRawStringLiteralToken || !seen.Add(literal.Token.ValueText))
                {
                    continue;
                }

                var line = literal.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                AddSample(samples, omissions, Locate(relative, line), DiagnosticMarkup.Replace(literal.Token.ValueText, string.Empty), cancellationToken);
            }
        }

        var readme = await File.ReadAllTextAsync(
            Path.Combine(RepositoryRoot.Path, "src", "E128.Analyzers", "README.md"), cancellationToken);
        foreach (Match match in DocumentationSamples.Matches(readme))
        {
            var line = readme.AsSpan(0, match.Index).Count('\n') + 1;
            AddSample(samples, omissions, Locate("src/E128.Analyzers/README.md", line), match.Groups["sample"].Value, cancellationToken);
        }

        return new Result(samples.AsReadOnly(), omissions.AsReadOnly());
    }

    /// <summary>
    ///     Returns <see langword="null" /> when the snippet parses inside a namespace block, or the
    ///     reason the harvest discards it.
    /// </summary>
    internal static string? OmissionReason(string sample, CancellationToken cancellationToken)
    {
        return HasParseErrors(Wrap(sample, 0, cancellationToken), cancellationToken)
            ? UnwrappedReason(sample, cancellationToken)
            : null;
    }

    private static void AddSample(List<SyntaxTree> samples, List<Omission> omissions, string origin, string sample, CancellationToken cancellationToken)
    {
        var tree = Wrap(sample, samples.Count, cancellationToken);
        if (HasParseErrors(tree, cancellationToken))
        {
            omissions.Add(new Omission(origin, UnwrappedReason(sample, cancellationToken)));
            return;
        }

        samples.Add(tree);
    }

    private static SyntaxTree Wrap(string sample, int index, CancellationToken cancellationToken)
    {
        var wrapped = string.Create(CultureInfo.InvariantCulture, $"namespace Fixture{index} {{\n{sample}\n}}");
        return CSharpSyntaxTree.ParseText(wrapped, ParseOptions, cancellationToken: cancellationToken);
    }

    private static string UnwrappedReason(string sample, CancellationToken cancellationToken)
    {
        return HasParseErrors(CSharpSyntaxTree.ParseText(sample, ParseOptions, cancellationToken: cancellationToken), cancellationToken)
            ? Fragment
            : FileScopeOnly;
    }

    private static string Locate(string path, int line)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{path}:{line}");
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

    /// <summary>
    ///     The wrapped snippets that parse and the snippets the harvest discarded.
    /// </summary>
    internal sealed record Result(IReadOnlyList<SyntaxTree> Samples, IReadOnlyList<Omission> Omissions);

    /// <summary>
    ///     A discarded snippet, its source location, and why the harvest dropped it.
    /// </summary>
    internal sealed record Omission(string Origin, string Reason);
}
