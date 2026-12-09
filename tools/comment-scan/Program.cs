#:property PublishAot=false
#:package CsCheck

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CsCheck;

namespace CommentScan;

internal static class Program
{
    private const int MaxIndentLength = 4;
    private const int EscapeLength = 2;
    private const int FailureExitCode = 1;
    private const int UsageExitCode = 2;
    private const int NoCommand = -1;
    private const int CmdCount = 0;
    private const int CmdList = 1;
    private const int CmdSelfTest = 2;
    private const int CmdPropertyTest = 3;

    private const string Usage = """
        usage: comment-scan count [--json] FILE...
               comment-scan list FILE...
               comment-scan self-test
               comment-scan prop-test
        """;

    private static readonly ImmutableArray<(string Line, bool Banned)> SelfTests =
    [
        ("// note", true),
        ("    // note", true),
        ("\t// note", true),
        ("/// doc", false),
        ("    /// doc", false),
        ("//// four", false),
        ("/* block */", true),
        ("    /* block */", true),
        ("var value = 1;", false),
        (string.Empty, false),
        ("    ", false),
        ("//", true),
        ("/", false),
        ("var value = 1; // note", true),
        ("var value = 1; /* note */", true),
        ("var url = \"http://example.com\";", false),
        ("var text = \"a // b\";", false),
        ("var quote = 'x'; // note", true),
        ("var path = @\"C:\\temp\";", false),
        ("var verbatim = @\"a\"\"b // c\";", false),
    ];

    private static async Task<int> Main(string[] args)
    {
        if (!TryParseArguments(args, out var command, out var json, out var files))
        {
            return UsageExitCode;
        }

        return command switch
        {
            CmdCount => await CountAsync(files, json).ConfigureAwait(false),
            CmdList => await ListAsync(files).ConfigureAwait(false),
            CmdSelfTest => RunSelfTests(),
            _ => RunProperties(),
        };
    }

    private static bool TryParseArguments(
        string[] args,
        out int command,
        out bool json,
        out ImmutableArray<string> files)
    {
        command = NoCommand;
        json = false;
        files = [];

        if (args.Length is 0)
        {
            Console.Error.WriteLine(Usage);
            return false;
        }

        command = args[0] switch
        {
            "count" => CmdCount,
            "list" => CmdList,
            "self-test" => CmdSelfTest,
            "prop-test" => CmdPropertyTest,
            _ => NoCommand,
        };

        if (command == NoCommand)
        {
            Console.Error.WriteLine(Invariant($"unknown command: {args[0]}"));
            Console.Error.WriteLine(Usage);
            return false;
        }

        var builder = ImmutableArray.CreateBuilder<string>();
        foreach (var arg in args.Skip(1))
        {
            if (string.Equals(arg, "--json", StringComparison.Ordinal))
            {
                json = true;
                continue;
            }

            builder.Add(arg);
        }

        files = builder.ToImmutable();
        return true;
    }

    internal static bool IsBannedComment(string line)
    {
        if (line.AsSpan().TrimStart().StartsWith("///".AsSpan(), StringComparison.Ordinal))
        {
            return false;
        }

        return FindCommentStart(line) >= 0;
    }

    /// <summary>
    ///     Returns the index of the first <c lang="csharp">//</c> or
    ///     <c lang="csharp">/*</c> outside a string or character literal, or -1.
    ///     A URL inside a string stays allowed.
    /// </summary>
    private static int FindCommentStart(string line)
    {
        var index = 0;
        while (index < line.Length)
        {
            var current = line[index];
            if (current is '"' or '\'')
            {
                index = SkipLiteral(line, index);
                continue;
            }

            if (current == '/' && index + 1 < line.Length && line[index + 1] is '/' or '*')
            {
                return index;
            }

            index++;
        }

        return -1;
    }

    /// <summary>
    ///     Returns the index just past the literal that starts at
    ///     <paramref name="start" />.
    /// </summary>
    private static int SkipLiteral(string line, int start)
    {
        var delimiter = line[start];
        var verbatim = start > 0 && line[start - 1] == '@';
        var index = start + 1;
        while (index < line.Length)
        {
            var current = line[index];
            if (verbatim)
            {
                if (current != delimiter)
                {
                    index++;
                    continue;
                }

                if (index + 1 < line.Length && line[index + 1] == delimiter)
                {
                    index += EscapeLength;
                    continue;
                }

                return index + 1;
            }

            if (current == '\\')
            {
                index += EscapeLength;
                continue;
            }

            if (current == delimiter)
            {
                return index + 1;
            }

            index++;
        }

        return line.Length;
    }

    internal static async Task<int> CountFileAsync(string path)
    {
        var lines = await File.ReadAllLinesAsync(path, CancellationToken.None).ConfigureAwait(false);
        return lines.Count(IsBannedComment);
    }

    private static async Task<int> CountAsync(ImmutableArray<string> files, bool json)
    {
        var rows = ImmutableArray.CreateBuilder<FileCount>(files.Length);
        foreach (var path in files)
        {
            rows.Add(new FileCount(path, await CountFileAsync(path).ConfigureAwait(false)));
        }

        var reported = rows.ToImmutable().Where(static row => row.Count is not 0).ToArray();

        if (json)
        {
            Console.WriteLine(ToJson(reported));
            return 0;
        }

        foreach (var row in reported)
        {
            Console.WriteLine(Invariant($"{row.Source}  {row.Count}"));
        }

        return 0;
    }

    private static string ToJson(FileCount[] rows)
    {
        var builder = new StringBuilder();
        builder.Append("{\"status\":\"clean\",\"files\":").Append(Invariant($"{rows.Length}"))
            .Append(",\"rows\":[");
        for (var index = 0; index < rows.Length; index++)
        {
            if (index is not 0)
            {
                builder.Append(',');
            }

            builder.Append("{\"path\":\"").Append(rows[index].Source).Append("\",\"count\":")
                .Append(Invariant($"{rows[index].Count}")).Append('}');
        }

        builder.Append("]}");
        return builder.ToString();
    }

    private static async Task<int> ListAsync(ImmutableArray<string> files)
    {
        foreach (var path in files)
        {
            var lines = await File.ReadAllLinesAsync(path, CancellationToken.None).ConfigureAwait(false);
            for (var index = 0; index < lines.Length; index++)
            {
                if (IsBannedComment(lines[index]))
                {
                    Console.WriteLine(Invariant($"{path}:{index + 1}:{lines[index]}"));
                }
            }
        }

        return 0;
    }

    private static int RunSelfTests()
    {
        var failures = 0;
        foreach (var (line, banned) in SelfTests)
        {
            if (IsBannedComment(line) == banned)
            {
                continue;
            }

            failures++;
            Console.WriteLine(Invariant($"FAIL banned={banned} line={line}"));
        }

        if (failures is not 0)
        {
            Console.Error.WriteLine(Invariant($"{failures} cases failed"));
            return FailureExitCode;
        }

        Console.WriteLine("All self-test cases passed.");
        return 0;
    }

    private static int RunProperties()
    {
        var indent = Gen.Int.Select(static value => new string(' ', value & MaxIndentLength));
        var word = Gen.Int.Select(static value => new string('a', value & MaxIndentLength));

        indent.Sample(static prefix => !IsBannedComment(prefix + "/// doc"));
        indent.Sample(static prefix => IsBannedComment(prefix + "// note"));
        indent.Sample(static prefix => IsBannedComment(prefix + "/* block */"));
        indent.Sample(static prefix => !IsBannedComment(prefix + "var value = 1;"));
        indent.Sample(static prefix => !IsBannedComment(prefix + "//// many"));

        word.Sample(static text => IsBannedComment("// " + text));
        word.Sample(static text => !IsBannedComment("/// " + text));
        word.Sample(static text => IsBannedComment("var value = 1; // " + text));
        word.Sample(static text => !IsBannedComment("var value = \"" + text + "//\";"));

        Console.WriteLine("All property cases passed.");
        return 0;
    }

    private static string Invariant(FormattableString value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    private sealed record FileCount(string Source, int Count);
}
