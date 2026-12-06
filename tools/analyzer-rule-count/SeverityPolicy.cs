using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace E128.Tools;

internal sealed class SeverityPolicy
{
    private const string PerIdPrefix = "dotnet_diagnostic.";
    private const string CategoryPrefix = "dotnet_analyzer_diagnostic.category-";
    private const string SeveritySuffix = ".severity";
    private const string BulkKey = "dotnet_analyzer_diagnostic.severity";
    private const string CsSection = "[*.cs]";
    private const string WarningsAsErrorsElement = "<TreatWarningsAsErrors>";

    private readonly FrozenDictionary<string, string> _perId;
    private readonly FrozenDictionary<string, string> _perCategory;
    private readonly string? _bulk;
    private readonly bool _warningsAreErrors;

    private SeverityPolicy(
        Dictionary<string, string> perId,
        Dictionary<string, string> perCategory,
        string? bulk,
        bool warningsAreErrors)
    {
        _perId = perId.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
        _perCategory = perCategory.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
        _bulk = bulk;
        _warningsAreErrors = warningsAreErrors;
    }

    internal static async Task<SeverityPolicy> LoadAsync(string root, CancellationToken cancellationToken)
    {
        var perId = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var perCategory = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string? bulk = null;

        await ParseAsync(
            Path.Combine(root, ".globalconfig"),
            applyOnlyInCsSection: false,
            perId,
            perCategory,
            value => bulk = value,
            cancellationToken).ConfigureAwait(false);

        await ParseAsync(
            Path.Combine(root, ".editorconfig"),
            applyOnlyInCsSection: true,
            perId,
            perCategory,
            value => bulk = value,
            cancellationToken).ConfigureAwait(false);

        var warningsAreErrors = await WarningsAreErrorsAsync(root, cancellationToken).ConfigureAwait(false);
        return new SeverityPolicy(perId, perCategory, bulk, warningsAreErrors);
    }

    internal string Resolve(string id, string category, bool enabledByDefault, string defaultSeverity)
    {
        if (_perId.TryGetValue(id, out var explicitId))
        {
            return explicitId;
        }

        if (category.Length > 0 && _perCategory.TryGetValue(category, out var explicitCategory))
        {
            return explicitCategory;
        }

        if (!enabledByDefault)
        {
            return "off";
        }

        return _bulk ?? defaultSeverity;
    }

    internal bool IsError(string severity)
    {
        return severity.Equals("error", StringComparison.OrdinalIgnoreCase)
               || (_warningsAreErrors && severity.Equals("warning", StringComparison.OrdinalIgnoreCase));
    }

    private static async Task ParseAsync(
        string path,
        bool applyOnlyInCsSection,
        Dictionary<string, string> perId,
        Dictionary<string, string> perCategory,
        Action<string> setBulk,
        CancellationToken cancellationToken)
    {
        string[] lines;
        try
        {
            lines = await File.ReadAllLinesAsync(path, cancellationToken).ConfigureAwait(false);
        }
        catch (FileNotFoundException)
        {
            return;
        }
        catch (DirectoryNotFoundException)
        {
            return;
        }

        var inCsSection = !applyOnlyInCsSection;
        foreach (var line in lines)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var trimmed = line.Trim();
            if (trimmed.Length is 0 || trimmed[0] is '#')
            {
                continue;
            }

            if (trimmed[0] is '[' && trimmed[^1] is ']')
            {
                inCsSection = !applyOnlyInCsSection || string.Equals(trimmed, CsSection, StringComparison.Ordinal);
                continue;
            }

            if (inCsSection)
            {
                Apply(trimmed, perId, perCategory, setBulk);
            }
        }
    }

    private static void Apply(
        string line,
        Dictionary<string, string> perId,
        Dictionary<string, string> perCategory,
        Action<string> setBulk)
    {
        var equals = line.IndexOf('=', StringComparison.Ordinal);
        if (equals <= 0)
        {
            return;
        }

        var key = line[..equals].Trim();
        var value = FirstToken(line[(equals + 1)..]);
        if (value.Length is 0)
        {
            return;
        }

        if (key.Equals(BulkKey, StringComparison.OrdinalIgnoreCase))
        {
            setBulk(value);
            return;
        }

        if (TryApplyCategory(key, value, perCategory))
        {
            return;
        }

        TryApplyId(key, value, perId);
    }

    private static bool TryApplyCategory(
        string key,
        string value,
        Dictionary<string, string> perCategory)
    {
        if (!key.StartsWith(CategoryPrefix, StringComparison.OrdinalIgnoreCase)
            || !key.EndsWith(SeveritySuffix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var category = key[CategoryPrefix.Length..^SeveritySuffix.Length];
        if (category.Length is 0)
        {
            return true;
        }

        perCategory[category] = value;
        return true;
    }

    private static void TryApplyId(string key, string value, Dictionary<string, string> perId)
    {
        if (!key.StartsWith(PerIdPrefix, StringComparison.OrdinalIgnoreCase)
            || !key.EndsWith(SeveritySuffix, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var id = key[PerIdPrefix.Length..^SeveritySuffix.Length];
        if (id.Length is 0 || id.AsSpan().IndexOf('.') >= 0)
        {
            return;
        }

        perId[id] = value;
    }

    private static string FirstToken(string text)
    {
        var start = 0;
        while (start < text.Length && char.IsWhiteSpace(text[start]))
        {
            start++;
        }

        var end = start;
        while (end < text.Length && !char.IsWhiteSpace(text[end]) && text[end] is not '#')
        {
            end++;
        }

        return text[start..end];
    }

    private static async Task<bool> WarningsAreErrorsAsync(string root, CancellationToken cancellationToken)
    {
        var path = Path.Combine(root, "Directory.Build.props");
        string[] lines;
        try
        {
            lines = await File.ReadAllLinesAsync(path, cancellationToken).ConfigureAwait(false);
        }
        catch (FileNotFoundException)
        {
            return false;
        }
        catch (DirectoryNotFoundException)
        {
            return false;
        }

        foreach (var line in lines)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var trimmed = line.Trim();
            if (!trimmed.StartsWith(WarningsAsErrorsElement, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            return trimmed.Contains(">true<", StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }
}
