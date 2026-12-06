using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis.Text;

namespace E128.Analyzers.Security;

/// <summary>
///     Reads the string values of an appsettings JSON document without a JSON library. The path
///     joins object members with <c lang="csharp">:</c> and array indexes with their position. The
///     reader accepts comments and a trailing comma, as the .NET configuration loader does, and
///     rejects nesting past 64 levels.
/// </summary>
internal sealed class AppSettingsSecretReader
{
    private const int MaxDepth = 64;

    private const int HexDigitCount = 4;

    private const int CommentMarkerLength = 2;

    private const char ByteOrderMark = (char)0xFEFF;

    private readonly string json;

    private readonly List<AppSettingsValue> values;

    private int position;

    private AppSettingsSecretReader(string json, List<AppSettingsValue> values, int position)
    {
        this.json = json;
        this.values = values;
        this.position = position;
    }

    internal static bool TryRead(string json, List<AppSettingsValue> values)
    {
        var start = json.Length > 0 && json[0] == ByteOrderMark ? 1 : 0;
        var reader = new AppSettingsSecretReader(json, values, start);

        if (reader.ReadDocument())
        {
            return true;
        }

        values.Clear();
        return false;
    }

    private bool ReadDocument()
    {
        SkipTrivia();

        if (!ReadValue(string.Empty, 1))
        {
            return false;
        }

        SkipTrivia();
        return position == json.Length;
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
            '"' => ReadStringValue(prefix),
            _ => SkipLiteral()
        };
    }

    private bool ReadObject(string prefix, int depth)
    {
        position++;

        while (true)
        {
            SkipTrivia();

            if (Peek() == '}')
            {
                position++;
                return true;
            }

            if (!ReadMember(prefix, depth))
            {
                return false;
            }

            SkipTrivia();

            if (Peek() == ',')
            {
                position++;
            }
            else if (Peek() != '}')
            {
                return false;
            }
        }
    }

    private bool ReadMember(string prefix, int depth)
    {
        if (Peek() != '"' || !ReadString(out var key))
        {
            return false;
        }

        SkipTrivia();

        if (Peek() != ':')
        {
            return false;
        }

        position++;

        var childPrefix = prefix.Length is 0 ? key : prefix + ":" + key;
        return ReadValue(childPrefix, depth + 1);
    }

    private bool ReadArray(string prefix, int depth)
    {
        position++;
        var index = 0;

        while (true)
        {
            SkipTrivia();

            if (Peek() == ']')
            {
                position++;
                return true;
            }

            if (!ReadElement(prefix, index, depth))
            {
                return false;
            }

            index++;
            SkipTrivia();

            if (Peek() == ',')
            {
                position++;
            }
            else if (Peek() != ']')
            {
                return false;
            }
        }
    }

    private bool ReadElement(string prefix, int index, int depth)
    {
        var segment = index.ToString(CultureInfo.InvariantCulture);
        var childPrefix = prefix.Length is 0 ? segment : prefix + ":" + segment;

        return ReadValue(childPrefix, depth + 1);
    }

    private bool ReadStringValue(string prefix)
    {
        var start = position;

        if (!ReadString(out var value))
        {
            return false;
        }

        values.Add(new AppSettingsValue(prefix, value, TextSpan.FromBounds(start, position)));
        return true;
    }

    private bool ReadString(out string value)
    {
        var builder = new StringBuilder();
        value = string.Empty;

        if (Peek() != '"')
        {
            return false;
        }

        position++;

        while (position < json.Length)
        {
            var character = json[position++];

            if (character == '"')
            {
                value = builder.ToString();
                return true;
            }

            if (character != '\\')
            {
                builder.Append(character);
                continue;
            }

            if (!ReadEscape(builder))
            {
                return false;
            }
        }

        return false;
    }

    private bool ReadEscape(StringBuilder builder)
    {
        if (position >= json.Length)
        {
            return false;
        }

        var escape = json[position++];

        if (escape == 'u')
        {
            return ReadUnicodeEscape(builder);
        }

        if (MapSimpleEscape(escape) is not { } mapped)
        {
            return false;
        }

        builder.Append(mapped);
        return true;
    }

    private static char? MapSimpleEscape(char escape)
    {
        return escape switch
        {
            '"' => '"',
            '\\' => '\\',
            '/' => '/',
            'b' => '\b',
            'f' => '\f',
            'n' => '\n',
            'r' => '\r',
            't' => '\t',
            _ => null
        };
    }

    private bool ReadUnicodeEscape(StringBuilder builder)
    {
        if (position + HexDigitCount > json.Length
            || !int.TryParse(
                json.Substring(position, HexDigitCount),
                NumberStyles.HexNumber,
                CultureInfo.InvariantCulture,
                out var code))
        {
            return false;
        }

        position += HexDigitCount;
        builder.Append((char)code);
        return true;
    }

    private bool SkipLiteral()
    {
        var start = position;

        while (position < json.Length
               && json[position] is not (',' or '}' or ']' or ' ' or '\t' or '\r' or '\n'))
        {
            position++;
        }

        return position > start;
    }

    private void SkipTrivia()
    {
        while (position < json.Length)
        {
            if (char.IsWhiteSpace(json[position]))
            {
                position++;
                continue;
            }

            if (!SkipComment())
            {
                return;
            }
        }
    }

    private bool SkipComment()
    {
        if (json[position] != '/' || position + 1 >= json.Length)
        {
            return false;
        }

        if (json[position + 1] == '/')
        {
            SkipLineComment();
            return true;
        }

        if (json[position + 1] != '*')
        {
            return false;
        }

        SkipBlockComment();
        return true;
    }

    private void SkipLineComment()
    {
        position += CommentMarkerLength;

        while (position < json.Length && json[position] is not ('\n' or '\r'))
        {
            position++;
        }
    }

    private void SkipBlockComment()
    {
        position += CommentMarkerLength;

        while (position + 1 < json.Length && !(json[position] == '*' && json[position + 1] == '/'))
        {
            position++;
        }

        position = position + 1 < json.Length ? position + CommentMarkerLength : json.Length;
    }

    private char Peek()
    {
        return position < json.Length ? json[position] : '\0';
    }
}
