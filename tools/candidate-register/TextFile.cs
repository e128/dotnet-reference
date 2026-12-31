using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CandidateRegister;

internal sealed class TextFile
{
    private const int TimestampSearchLines = 4;

    private readonly List<string> _lines;
    private readonly ReadOnlyCollection<string> _linesView;
    private readonly string _newline;
    private readonly bool _trailingNewline;

    private TextFile(List<string> lines, string newline, bool trailingNewline)
    {
        _lines = lines;
        _linesView = lines.AsReadOnly();
        _newline = newline;
        _trailingNewline = trailingNewline;
    }

    internal IReadOnlyList<string> Lines => _linesView;

    internal static async Task<TextFile> ReadAsync(string path)
    {
        var text = await File.ReadAllTextAsync(path, Encoding.UTF8, CancellationToken.None).ConfigureAwait(false);
        var newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal);
        var trailingNewline = normalized.Length > 0 && normalized[^1] == '\n';
        var lines = new List<string>(normalized.Split('\n'));
        if (trailingNewline && lines.Count > 0 && lines[^1].Length is 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        return new TextFile(lines, newline, trailingNewline);
    }

    internal void InsertLine(int index, string text)
    {
        _lines.Insert(index, text);
    }

    internal void InsertLines(int index, IEnumerable<string> lines)
    {
        _lines.InsertRange(index, lines);
    }

    internal int SectionEnd(int headingIndex)
    {
        for (var index = headingIndex + 1; index < _lines.Count; index++)
        {
            if (_lines[index].StartsWith("## ", StringComparison.Ordinal))
            {
                return index;
            }
        }

        return _lines.Count;
    }

    internal void SetLine(int index, string text)
    {
        _lines[index] = text;
    }

    internal void AddLine(string text)
    {
        _lines.Add(text);
    }

    internal void AddLines(IEnumerable<string> lines)
    {
        _lines.AddRange(lines);
    }

    internal int FindRow(string heading)
    {
        for (var index = 0; index < _lines.Count; index++)
        {
            if (string.Equals(_lines[index].Trim(), heading, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    internal int FindHeader(int headingIndex)
    {
        if (headingIndex < 0)
        {
            return -1;
        }

        for (var index = headingIndex + 1; index < _lines.Count; index++)
        {
            var line = _lines[index];
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                return -1;
            }

            if (line.StartsWith("| Pattern", StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    internal int TableEnd(int headerIndex)
    {
        var cursor = headerIndex + 1;
        if (cursor < _lines.Count && IsRule(_lines[cursor]))
        {
            cursor++;
        }

        while (cursor < _lines.Count && _lines[cursor].StartsWith("| ", StringComparison.Ordinal))
        {
            cursor++;
        }

        return cursor;
    }

    internal void TrimTrailingBlank()
    {
        while (_lines.Count > 0 && _lines[^1].Length is 0)
        {
            _lines.RemoveAt(_lines.Count - 1);
        }
    }

    internal void Stamp()
    {
        var stamp = $"*Updated: {RegisterWriter.NowTimestamp()}*";
        var limit = Math.Min(TimestampSearchLines, _lines.Count);
        for (var index = 0; index < limit; index++)
        {
            if (_lines[index].StartsWith("*Updated: ", StringComparison.Ordinal))
            {
                _lines[index] = stamp;
                return;
            }
        }
    }

    internal Task WriteAsync(string path)
    {
        var text = string.Join(_newline, _lines);
        if (_trailingNewline || text.Length is 0)
        {
            text += _newline;
        }

        return File.WriteAllTextAsync(path, text, new UTF8Encoding(false), CancellationToken.None);
    }

    private static bool IsRule(string line)
    {
        var trimmed = line.Trim();
        if (trimmed.Length is 0 || trimmed[0] != '|')
        {
            return false;
        }

        foreach (var character in trimmed)
        {
            if (character is not ('|' or '-' or ' ' or ':'))
            {
                return false;
            }
        }

        return true;
    }
}
