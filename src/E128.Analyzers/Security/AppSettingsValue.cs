using Microsoft.CodeAnalysis.Text;

namespace E128.Analyzers.Security;

/// <summary>
///     One string value in an appsettings document, with its full key path and the span that
///     covers the quoted token.
/// </summary>
internal sealed class AppSettingsValue
{
    internal AppSettingsValue(string key, string value, TextSpan span)
    {
        Key = key;
        Value = value;
        Span = span;
    }

    internal string Key { get; }

    internal string Value { get; }

    internal TextSpan Span { get; }
}
