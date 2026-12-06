using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Security;

/// <summary>
///     E128284: Flags a secret written in an <c lang="csharp">appsettings*.json</c> file. A settings file is
///     usually committed, so the secret reaches git history and every deployment package. Ported
///     from DotnetSecurityAnalyzers DSA006.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AppSettingsSecretAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128284";

    private const string DevelopmentSettingsFileName = "appsettings.Development.json";

    private static readonly string[] SecretSuffixes =
    [
        "password",
        "secret",
        "secretkey",
        "apikey",
        "signingkey",
        "accountkey",
        "privatekey",
        "accesskey"
    ];

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Secret stored in appsettings",
        "The appsettings file stores a secret in plain text. Move it to a secret store.",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true,
        "A settings file is usually committed, so the secret reaches git history and every deployment package. Ported from DotnetSecurityAnalyzers DSA006.",
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationAction(AnalyzeCompilation);
    }

    private static void AnalyzeCompilation(CompilationAnalysisContext context)
    {
        foreach (var file in context.Options.AdditionalFiles)
        {
            if (!IsSettingsFile(file.Path) || file.GetText(context.CancellationToken) is not { } text)
            {
                continue;
            }

            var values = new List<AppSettingsValue>();
            if (!AppSettingsSecretReader.TryRead(text.ToString(), values))
            {
                continue;
            }

            foreach (var candidate in values)
            {
                if (!IsSecret(candidate.Key, candidate.Value))
                {
                    continue;
                }

                var lineSpan = text.Lines.GetLinePositionSpan(candidate.Span);
                var location = Location.Create(file.Path, candidate.Span, lineSpan);
                context.ReportDiagnostic(Diagnostic.Create(Rule, location));
            }
        }
    }

    private static bool IsSettingsFile(string path)
    {
        var name = Path.GetFileName(path);

        return name.StartsWith("appsettings", StringComparison.OrdinalIgnoreCase)
               && name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
               && !string.Equals(name, DevelopmentSettingsFileName, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsSecret(string key, string value)
    {
        if (HasConnectionStringPassword(value))
        {
            return true;
        }

        var segments = key.Split(':');
        var leaf = segments[segments.Length - 1];

        if (string.Equals(leaf, "Key", StringComparison.OrdinalIgnoreCase)
            && HasJwtSection(segments)
            && IsKeyValueCandidate(value))
        {
            return true;
        }

        var normalized = leaf.Replace("_", string.Empty).Replace("-", string.Empty);

        return IsKeyValueCandidate(value) && EndsWithSecretSuffix(normalized);
    }

    private static bool HasJwtSection(string[] segments)
    {
        for (var i = 0; i < segments.Length - 1; i++)
        {
            if (segments[i].Contains("Jwt", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool EndsWithSecretSuffix(string name)
    {
        foreach (var suffix in SecretSuffixes)
        {
            if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasConnectionStringPassword(string value)
    {
        if (value.IndexOf(';') < 0)
        {
            return false;
        }

        foreach (var pair in value.Split(';'))
        {
            var separator = pair.IndexOf('=');
            if (separator <= 0)
            {
                continue;
            }

            var key = pair.Substring(0, separator).Trim();
            var password = pair.Substring(separator + 1).Trim();

            if ((string.Equals(key, "password", StringComparison.OrdinalIgnoreCase)
                 || string.Equals(key, "pwd", StringComparison.OrdinalIgnoreCase))
                && !IsPlaceholder(password))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsKeyValueCandidate(string value)
    {
        return value.Length >= 4
               && !ContainsWhitespace(value)
               && !value.StartsWith("/", StringComparison.Ordinal)
               && value.IndexOf("://", StringComparison.Ordinal) < 0
               && !IsPlaceholder(value)
               && !string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)
               && !string.Equals(value, "false", StringComparison.OrdinalIgnoreCase);
    }

    private static bool ContainsWhitespace(string value)
    {
        foreach (var character in value)
        {
            if (char.IsWhiteSpace(character))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsPlaceholder(string value)
    {
        return value.Length is 0
               || (value.StartsWith("<", StringComparison.Ordinal) && value.EndsWith(">", StringComparison.Ordinal))
               || value.StartsWith("${", StringComparison.Ordinal)
               || value.StartsWith("{", StringComparison.Ordinal)
               || value.IndexOf("CHANGE_ME", StringComparison.OrdinalIgnoreCase) >= 0
               || value.StartsWith("your-", StringComparison.OrdinalIgnoreCase)
               || string.Equals(value, "xxx", StringComparison.OrdinalIgnoreCase)
               || string.Equals(value, "****", StringComparison.Ordinal)
               || value.IndexOf("example", StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
