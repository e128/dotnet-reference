using System.Linq;
using System.Threading.Tasks;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class RegexReplacementValueAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<RegexReplacementValueAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSecretParameterIsReplacement()
    {
        return VerifyAsync("""
            using System.Text.RegularExpressions;

            class C
            {
                string M(string text, string secret)
                {
                    return Regex.Replace(text, @"\$token", {|E128384:secret|});
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenInstanceOverloadAndOptionsAreUsed()
    {
        return VerifyAsync("""
            using System;
            using System.Text.RegularExpressions;

            class C
            {
                private readonly Regex _pattern = new Regex(@"\$token");

                void M(string text, string secret)
                {
                    _ = Regex.Replace(text, @"\$token", {|E128384:secret|}, RegexOptions.IgnoreCase);
                    _ = _pattern.Replace(text, {|E128384:secret|});
                    _ = _pattern.Replace(text, {|E128384:secret|}, 1);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenNamedArgumentIsReplacement()
    {
        return VerifyAsync("""
            using System.Text.RegularExpressions;

            class C
            {
                string M(string text, string secret)
                {
                    return Regex.Replace(replacement: {|E128384:secret|}, input: text, pattern: @"\$token");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenReplacementIsCompositeOrRuntimeCall()
    {
        return VerifyAsync("""
            using System.Text.RegularExpressions;

            class C
            {
                void M(string text, string secret, bool flag)
                {
                    _ = Regex.Replace(text, @"\$token", {|E128384:$"[{secret}]"|});
                    _ = Regex.Replace(text, @"\$token", {|E128384:"[" + secret + "]"|});
                    _ = Regex.Replace(text, @"\$token", {|E128384:flag ? secret : "x"|});
                    _ = Regex.Replace(text, @"\$token", {|E128384:secret ?? "x"|});
                    _ = Regex.Replace(text, @"\$token", {|E128384:secret.Trim()|});
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLocalAliasHoldsRuntimeSecret()
    {
        return VerifyAsync("""
            using System.Text.RegularExpressions;

            class C
            {
                string M(string text, string secret)
                {
                    var value = secret;
                    return Regex.Replace(text, @"\$token", {|E128384:value|});
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenReplacementIsConstantOrEmpty()
    {
        return VerifyAsync("""
            using System.Text.RegularExpressions;

            class C
            {
                private const string Marker = "[m]";

                void M(string text)
                {
                    _ = Regex.Replace(text, @"\$token", "[redacted]");
                    _ = Regex.Replace(text, @"\$token", "$1");
                    _ = Regex.Replace(text, @"\$token", string.Empty);
                    _ = Regex.Replace(text, @"\$token", Marker);
                    _ = Regex.Replace(text, @"\$token", $"{Marker}-{Marker}");
                    _ = Regex.Replace(text, @"\$token", "a" + Marker);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMatchEvaluatorOverloadIsUsed()
    {
        return VerifyAsync("""
            using System.Text.RegularExpressions;

            class C
            {
                private readonly Regex _pattern = new Regex(@"\$token");

                string Evaluate(Match match) => match.Value;

                void M(string text, string secret)
                {
                    _ = Regex.Replace(text, @"\$token", m => secret);
                    _ = Regex.Replace(text, @"\$token", (Match m) => secret, RegexOptions.IgnoreCase);
                    _ = _pattern.Replace(text, m => secret);
                    _ = _pattern.Replace(text, Evaluate);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenReplacementIsDollarEscaped()
    {
        return AnalyzerTestRunner.VerifyAsync<RegexReplacementValueAnalyzer>(
            """
            using System.Text.RegularExpressions;

            class C
            {
                string M(string text, string secret)
                {
                    var escaped = secret.Replace("$", "$$");
                    return Regex.Replace(text, @"\$token", escaped);
                }
            }
            """,
            options: new AnalyzerTestOptions { MarkupOptions = MarkupOptions.TreatPositionIndicatorsAsCode });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenNameMarksTemplateOrReadOnlyMask()
    {
        return VerifyAsync("""
            using System.Text.RegularExpressions;

            class C
            {
                private static readonly string Mask = "[redacted]";
                private int index = 3;

                void M(string text, string replacementTemplate)
                {
                    var localMask = "****";
                    _ = Regex.Replace(text, @"\d+", localMask);
                    _ = Regex.Replace(text, @"\d+", Mask);
                    _ = Regex.Replace(text, @"\d+", replacementTemplate);
                    _ = Regex.Replace(text, @"\d+", $"#{index}");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenProjectDeclaresRegexLookalike()
    {
        return VerifyAsync("""
            namespace System.Text.RegularExpressions
            {
                public sealed class Regex
                {
                    public static string Replace(string input, string pattern, string replacement) => replacement;
                }
            }

            class C
            {
                string M(string text, string secret)
                {
                    return System.Text.RegularExpressions.Regex.Replace(text, "x", secret);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Descriptor_IsAWarningInTheSecurityCategory()
    {
        var descriptor = new RegexReplacementValueAnalyzer().SupportedDiagnostics.Single();

        Assert.Equal("E128384", descriptor.Id);
        Assert.Equal("E128-Security", descriptor.Category);
        Assert.Equal(DiagnosticSeverity.Warning, descriptor.DefaultSeverity);
    }
}
