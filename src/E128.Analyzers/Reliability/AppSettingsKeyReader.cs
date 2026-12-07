using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Reads the key paths of an appsettings JSON document without a JSON library. An object member
///     adds <c lang="csharp">Parent:Name</c>, and an array element adds
///     <c lang="csharp">Parent:Index</c>. Values are skipped. The reader accepts comments and a
///     trailing comma, as the .NET configuration loader does, and rejects nesting past 64 levels.
/// </summary>
internal sealed class AppSettingsKeyReader
{
    private const int MaxDepth = 64;
    private const int HexDigitCount = 4;
    private const int CommentMarkerLength = 2;

    private readonly string _json;
    private readonly ImmutableHashSet<string>.Builder _keys;
    private int _position;

    private AppSettingsKeyReader(string json, ImmutableHashSet<string>.Builder keys)
    {
        _json = json;
        _keys = keys;
    }

    /// <summary>
    ///     Adds every key path in <paramref name="json" /> to <paramref name="keys" />. Returns false
    ///     when the text is not a well-formed document.
    /// </summary>
    internal static bool TryRead(string json, ImmutableHashSet<string>.Builder keys)
    {
        var parsed = ImmutableHashSet.CreateBuilder(StringComparer.OrdinalIgnoreCase);
        var reader = new AppSettingsKeyReader(json, parsed);

        if (reader._json.Length > 0 && reader._json[0] == '\uFEFF')
        {
            reader._position = 1;
        }

        reader.SkipTrivia();
        if (reader._position >= reader._json.Length || reader._json[reader._position] is not ('{' or '['))
        {
            return false;
        }

        if (!reader.ReadValue(string.Empty, 1))
        {
            return false;
        }

        reader.SkipTrivia();

        if (reader._position != reader._json.Length)
        {
            return false;
        }

        foreach (var key in parsed)
        {
            _ = keys.Add(key);
        }

        return true;
    }

    private bool ReadValue(string prefix, int depth)
    {
        if (depth > MaxDepth)
        {
            return false;
        }

        SkipTrivia();

        return Peek() switch
        {
            '{' => ReadObject(prefix, depth),
            '[' => ReadArray(prefix, depth),
            '"' => ReadString(out _),
            _ => SkipLiteral()
        };
    }

    private bool ReadObject(string prefix, int depth)
    {
        _position++;

        while (true)
        {
            SkipTrivia();

            if (Peek() == '}')
            {
                _position++;
                return true;
            }

            if (!ReadMember(prefix, depth))
            {
                return false;
            }

            SkipTrivia();

            if (Peek() == ',')
            {
                _position++;
            }
            else if (Peek() != '}')
            {
                return false;
            }
        }
    }

    private bool ReadMember(string prefix, int depth)
    {
        if (Peek() != '"' || !ReadString(out var name))
        {
            return false;
        }

        SkipTrivia();

        if (Peek() != ':')
        {
            return false;
        }

        _position++;

        var path = prefix.Length is 0 ? name : prefix + ":" + name;
        _ = _keys.Add(path);

        return ReadValue(path, depth + 1);
    }

    private bool ReadArray(string prefix, int depth)
    {
        _position++;
        var index = 0;

        while (true)
        {
            SkipTrivia();

            if (Peek() == ']')
            {
                _position++;
                return true;
            }

            var path = prefix.Length is 0
                ? index.ToString(CultureInfo.InvariantCulture)
                : prefix + ":" + index.ToString(CultureInfo.InvariantCulture);
            _ = _keys.Add(path);
            index++;

            if (!ReadValue(path, depth + 1))
            {
                return false;
            }

            SkipTrivia();

            if (Peek() == ',')
            {
                _position++;
            }
            else if (Peek() != ']')
            {
                return false;
            }
        }
    }

    private bool ReadString(out string value)
    {
        var builder = new StringBuilder();
        value = string.Empty;
        _position++;

        while (_position < _json.Length)
        {
            var current = _json[_position++];

            if (current == '"')
            {
                value = builder.ToString();
                return true;
            }

            if (current < ' ')
            {
                return false;
            }

            if (current != '\\')
            {
                builder.Append(current);
            }
            else if (!TryReadEscape(builder))
            {
                return false;
            }
        }

        return false;
    }

    private bool TryReadEscape(StringBuilder builder)
    {
        if (_position >= _json.Length)
        {
            return false;
        }

        var escape = _json[_position++];

        switch (escape)
        {
            case '"' or '\\' or '/':
                builder.Append(escape);
                return true;

            case 'b':
                builder.Append('\b');
                return true;

            case 'f':
                builder.Append('\f');
                return true;

            case 'n':
                builder.Append('\n');
                return true;

            case 'r':
                builder.Append('\r');
                return true;

            case 't':
                builder.Append('\t');
                return true;

            case 'u':
                return TryReadUnicodeEscape(builder);
            default:
                return false;
        }
    }

    private bool TryReadUnicodeEscape(StringBuilder builder)
    {
        if (_position + HexDigitCount > _json.Length
            || !int.TryParse(
                _json.Substring(_position, HexDigitCount),
                NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture,
                out var code))
        {
            return false;
        }

        _position += HexDigitCount;
        builder.Append((char)code);

        return true;
    }

    private bool SkipLiteral()
    {
        var start = _position;

        while (_position < _json.Length && !IsLiteralEnd(_json[_position]))
        {
            _position++;
        }

        if (_position == start)
        {
            return false;
        }

        var token = _json.Substring(start, _position - start);

        return string.Equals(token, "true", StringComparison.Ordinal)
               || string.Equals(token, "false", StringComparison.Ordinal)
               || string.Equals(token, "null", StringComparison.Ordinal)
               || IsJsonNumber(token);
    }

    private static bool IsJsonNumber(string token)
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

        index++;

        while (index < token.Length && IsDigit(token[index]))
        {
            index++;
        }

        return index;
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

        while (index < token.Length && IsDigit(token[index]))
        {
            index++;
        }

        return index;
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

    private static bool IsLiteralEnd(char character)
    {
        return character is ',' or '}' or ']' or '/' || char.IsWhiteSpace(character);
    }

    private void SkipTrivia()
    {
        while (_position < _json.Length)
        {
            if (char.IsWhiteSpace(_json[_position]))
            {
                _position++;
            }
            else if (StartsWithAt("//"))
            {
                SkipLineComment();
            }
            else if (StartsWithAt("/*"))
            {
                SkipBlockComment();
            }
            else
            {
                return;
            }
        }
    }

    private void SkipLineComment()
    {
        while (_position < _json.Length && _json[_position] != '\n')
        {
            _position++;
        }
    }

    private void SkipBlockComment()
    {
        var end = _json.IndexOf("*/", _position + CommentMarkerLength, StringComparison.Ordinal);
        _position = end < 0 ? _json.Length : end + CommentMarkerLength;
    }

    private bool StartsWithAt(string text)
    {
        return string.CompareOrdinal(_json, _position, text, 0, text.Length) is 0;
    }

    private char Peek()
    {
        return _position < _json.Length ? _json[_position] : '\0';
    }
}
