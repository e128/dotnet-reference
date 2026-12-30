using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace E128.Analyzers;

/// <summary>
///     Reads the literal tokens that the appsettings readers skip: <c lang="csharp">true</c>,
///     <c lang="csharp">false</c>, <c lang="csharp">null</c>, and a JSON number. A token that
///     breaks the JSON grammar makes the document one that the .NET configuration loader
///     rejects.
/// </summary>
internal static class JsonLiterals
{
    private static readonly ImmutableHashSet<string> Keywords =
        ImmutableHashSet.Create(StringComparer.Ordinal, "true", "false", "null");

    /// <summary>
    ///     True for a character that ends a literal: a separator, a closing bracket, the start of a
    ///     comment, or white space.
    /// </summary>
    internal static bool IsEnd(char character)
    {
        return character is ',' or '}' or ']' or '/' || char.IsWhiteSpace(character);
    }

    /// <summary>
    ///     Advances <paramref name="position" /> past the literal that starts there. Returns false
    ///     when the token breaks the JSON grammar.
    /// </summary>
    internal static bool TrySkip(string json, ref int position)
    {
        var start = position;

        while (position < json.Length && !IsEnd(json[position]))
        {
            position++;
        }

        return position > start && IsValid(json.Substring(start, position - start));
    }

    /// <summary>
    ///     Reads the four hex digits of a <c lang="csharp">\u</c> escape at
    ///     <paramref name="position" /> and advances past them.
    /// </summary>
    internal static bool TryAppendUnicodeEscape(string json, ref int position, StringBuilder builder)
    {
        const int hexDigitCount = 4;

        if (position + hexDigitCount > json.Length
            || !int.TryParse(
                json.Substring(position, hexDigitCount),
                NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture,
                out var code))
        {
            return false;
        }

        position += hexDigitCount;
        builder.Append((char)code);
        return true;
    }

    /// <summary>
    ///     True when <paramref name="token" /> is <c lang="csharp">true</c>,
    ///     <c lang="csharp">false</c>, <c lang="csharp">null</c>, or a JSON number.
    /// </summary>
    internal static bool IsValid(string token)
    {
        return Keywords.Contains(token) || IsNumber(token);
    }

    private static bool IsNumber(string token)
    {
        var index = SkipInteger(token, 0);

        if (index < 0)
        {
            return false;
        }

        index = SkipFraction(token, index);
        if (index < 0)
        {
            return false;
        }

        index = SkipExponent(token, index);

        return index == token.Length;
    }

    private static int SkipInteger(string token, int index)
    {
        if (index < token.Length && token[index] == '-')
        {
            index++;
        }

        if (index >= token.Length)
        {
            return -1;
        }

        if (token[index] == '0')
        {
            return index + 1;
        }

        if (token[index] is < '1' or > '9')
        {
            return -1;
        }

        return SkipDigits(token, index + 1);
    }

    private static int SkipFraction(string token, int index)
    {
        if (index >= token.Length || token[index] != '.')
        {
            return index;
        }

        index++;

        if (index >= token.Length || !IsDigit(token[index]))
        {
            return -1;
        }

        return SkipDigits(token, index);
    }

    private static int SkipExponent(string token, int index)
    {
        if (index >= token.Length || token[index] is not ('e' or 'E'))
        {
            return index;
        }

        index++;

        if (index < token.Length && token[index] is '+' or '-')
        {
            index++;
        }

        if (index >= token.Length || !IsDigit(token[index]))
        {
            return -1;
        }

        return SkipDigits(token, index);
    }

    private static int SkipDigits(string token, int index)
    {
        while (index < token.Length && IsDigit(token[index]))
        {
            index++;
        }

        return index;
    }

    private static bool IsDigit(char character)
    {
        return character is >= '0' and <= '9';
    }
}
