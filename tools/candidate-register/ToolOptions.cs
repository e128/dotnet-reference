using System;
using System.Collections.Immutable;
using System.Globalization;

namespace CandidateRegister;

internal sealed class ToolOptions
{
    private const int MinScoreLength = 3;
    private const int DenominatorIndexFromEnd = 2;
    private const char ScoreNumerator = '5';
    private const char ScoreSlash = '/';
    private const decimal MaxScore = 5m;

    private static readonly AddValues EmptyValues = new(
        string.Empty,
        string.Empty,
        string.Empty,
        string.Empty,
        string.Empty,
        string.Empty,
        string.Empty,
        "design",
        "cs",
        "(none)");

    private static readonly AddFlags NoFlags = new(null, Json: false, DryRun: false, Force: false);

    private static readonly ImmutableHashSet<string> ValueOptions = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "--section",
        "--pattern",
        "--source",
        "--score",
        "--status",
        "--notes",
        "--why",
        "--class",
        "--lang",
        "--file");

    private ToolOptions(CommandKind kind, ImmutableArray<string> terms, AddValues values, AddFlags flags)
    {
        Kind = kind;
        Terms = terms;
        Section = values.Section;
        Pattern = values.Pattern;
        Source = values.Source;
        Score = values.Score;
        Status = values.Status;
        Notes = values.Notes;
        Why = values.Why;
        ClassName = values.ClassName;
        Lang = values.Lang;
        File = values.File;
        Root = flags.Root;
        Json = flags.Json;
        DryRun = flags.DryRun;
        Force = flags.Force;
    }

    internal CommandKind Kind { get; }

    internal ImmutableArray<string> Terms { get; }

    internal string Section { get; }

    internal string Pattern { get; }

    internal string Source { get; }

    internal string Score { get; }

    internal string Status { get; }

    internal string Notes { get; }

    internal string Why { get; }

    internal string ClassName { get; }

    internal string Lang { get; }

    internal string File { get; }

    internal string? Root { get; }

    internal bool Json { get; }

    internal bool DryRun { get; }

    internal bool Force { get; }

    internal static string HelpText { get; } = """
        usage: candidate-register search <term>... [--json] [--root DIR]
               candidate-register add --section open|deferred --pattern TEXT --source TEXT
                                      --score N/5 --notes TEXT [--status new|planned|deferred]
                                      [--force] [--dry-run] [--json] [--root DIR]
               candidate-register add --section ledger --pattern TEXT --why TEXT --source TEXT
                                      [--class correctness|design|style] [--lang cs]
                                      [--file PATH] [--dry-run] [--json] [--root DIR]
               candidate-register self-test
               candidate-register --help

        Search reads index.md, catalog.md, skipped-decisions.md, and capture-ledger.md.
        Add inserts a row into the open or deferred table, or updates the capture ledger.
        A pattern that matches an existing row is reported as a duplicate unless --force is set.
        """;

    internal static ToolOptions? TryParse(string[] args, out string error)
    {
        error = string.Empty;
        if (args.Length is 0 || IsHelp(args[0]))
        {
            return HelpOptions();
        }

        var command = args[0];
        if (string.Equals(command, "self-test", StringComparison.Ordinal))
        {
            return ParseSelfTest(args, out error);
        }

        if (string.Equals(command, "search", StringComparison.Ordinal))
        {
            return ParseSearch(args, out error);
        }

        if (string.Equals(command, "add", StringComparison.Ordinal))
        {
            return ParseAdd(args, out error);
        }

        return Fail($"unknown command: {command}", out error);
    }

    private static ToolOptions HelpOptions()
    {
        return new ToolOptions(CommandKind.Help, [], EmptyValues, NoFlags);
    }

    private static ToolOptions? Fail(string message, out string error)
    {
        error = message;
        return null;
    }

    private static ToolOptions? ParseSelfTest(string[] args, out string error)
    {
        if (args.Length is not 1)
        {
            return Fail("self-test takes no arguments", out error);
        }

        error = string.Empty;
        return new ToolOptions(CommandKind.SelfTest, [], EmptyValues, NoFlags);
    }

    private static ToolOptions? ParseSearch(string[] args, out string error)
    {
        var terms = ImmutableArray.CreateBuilder<string>();
        var json = false;
        string? root = null;
        for (var index = 1; index < args.Length; index++)
        {
            var argument = args[index];
            if (string.Equals(argument, "--json", StringComparison.Ordinal))
            {
                json = true;
                continue;
            }

            if (string.Equals(argument, "--root", StringComparison.Ordinal))
            {
                if (!TryNextValue(args, ref index, argument, out var value, out error))
                {
                    return null;
                }

                root = value;
                continue;
            }

            if (IsHelp(argument))
            {
                error = string.Empty;
                return HelpOptions();
            }

            if (argument.Length > 0 && argument[0] == '-')
            {
                return Fail($"unknown flag: {argument}", out error);
            }

            terms.Add(argument);
        }

        if (terms.Count is 0)
        {
            return Fail("search needs at least one term", out error);
        }

        error = string.Empty;
        return new ToolOptions(CommandKind.Search, terms.ToImmutable(), EmptyValues, new AddFlags(root, json, DryRun: false, Force: false));
    }

    private static ToolOptions? ParseAdd(string[] args, out string error)
    {
        var state = new AddParseState();
        for (var index = 1; index < args.Length; index++)
        {
            var argument = args[index];
            if (IsHelp(argument))
            {
                error = string.Empty;
                return HelpOptions();
            }

            if (TryApplyAddFlag(argument, state))
            {
                continue;
            }

            if (!ValueOptions.Contains(argument))
            {
                return Fail($"unknown flag: {argument}", out error);
            }

            if (!TryNextValue(args, ref index, argument, out var value, out error))
            {
                return null;
            }

            if (!TryApplyAddValue(argument, value, state))
            {
                return Fail($"unsupported option: {argument}", out error);
            }
        }

        var values = new AddValues(
            state.Section,
            state.Pattern,
            state.Source,
            state.Score,
            state.Status,
            state.Notes,
            state.Why,
            state.ClassName,
            state.Lang,
            state.File);
        var flags = new AddFlags(state.Root, state.Json, state.DryRun, state.Force);
        return ValidateAdd(values, flags, out error);
    }

    private static bool TryApplyAddFlag(string argument, AddParseState state)
    {
        switch (argument)
        {
            case "--json":
                state.Json = true;
                return true;
            case "--dry-run":
                state.DryRun = true;
                return true;
            case "--force":
                state.Force = true;
                return true;
            default:
                return false;
        }
    }

    private static bool TryApplyAddValue(string argument, string value, AddParseState state)
    {
        return TryApplyCoreValue(argument, value, state) || TryApplyDetailValue(argument, value, state);
    }

    private static bool TryApplyCoreValue(string argument, string value, AddParseState state)
    {
        switch (argument)
        {
            case "--section":
                state.Section = value;
                return true;
            case "--pattern":
                state.Pattern = value;
                return true;
            case "--source":
                state.Source = value;
                return true;
            case "--score":
                state.Score = value;
                return true;
            case "--status":
                state.Status = value;
                return true;
            default:
                return false;
        }
    }

    private static bool TryApplyDetailValue(string argument, string value, AddParseState state)
    {
        switch (argument)
        {
            case "--notes":
                state.Notes = value;
                return true;
            case "--why":
                state.Why = value;
                return true;
            case "--class":
                state.ClassName = value;
                return true;
            case "--lang":
                state.Lang = value;
                return true;
            case "--file":
                state.File = value;
                return true;
            default:
                return false;
        }
    }

    private static ToolOptions? ValidateAdd(AddValues values, AddFlags flags, out string error)
    {
        if (!IsOneOf(values.Section, "open", "deferred", "ledger"))
        {
            return Fail("--section must be open, deferred, or ledger", out error);
        }

        if (values.Pattern.Length is 0 || !IsSingleLine(values.Pattern))
        {
            return Fail("--pattern is required and must be one line", out error);
        }

        if (values.Source.Length is 0 || !IsSingleLine(values.Source))
        {
            return Fail("--source is required and must be one line", out error);
        }

        if (string.Equals(values.Section, "ledger", StringComparison.Ordinal))
        {
            if (!ValidateLedgerFields(values, out error))
            {
                return null;
            }
        }
        else if (!TryValidateTableFields(values, out values, out error))
        {
            return null;
        }

        error = string.Empty;
        return new ToolOptions(CommandKind.Add, [], values, flags);
    }

    private static bool ValidateLedgerFields(AddValues values, out string error)
    {
        if (values.Why.Length is 0 || !IsSingleLine(values.Why))
        {
            error = "--why is required for a ledger entry and must be one line";
            return false;
        }

        if (!IsSingleLine(values.ClassName) || !IsSingleLine(values.Lang) || !IsSingleLine(values.File))
        {
            error = "--class, --lang, and --file must be one line";
            return false;
        }

        error = string.Empty;
        return true;
    }

    private static bool TryValidateTableFields(AddValues values, out AddValues result, out string error)
    {
        result = values;
        if (!IsTableCell(values.Pattern) || !IsTableCell(values.Source) || !IsTableCell(values.Notes))
        {
            error = "pattern, source, and notes must not contain '|' or line breaks";
            return false;
        }

        if (values.Notes.Length is 0)
        {
            error = "--notes is required for a table row";
            return false;
        }

        if (!IsTableScore(values.Score))
        {
            error = "--score must look like 3/5 or 4.5/5";
            return false;
        }

        var status = values.Status.Length is 0
            ? (string.Equals(values.Section, "open", StringComparison.Ordinal) ? "new" : "deferred")
            : values.Status;
        if (!IsOneOf(status, "new", "planned", "deferred"))
        {
            error = "--status must be new, planned, or deferred";
            return false;
        }

        result = values with { Status = status };
        error = string.Empty;
        return true;
    }

    private static bool IsOneOf(string value, string first, string second, string third)
    {
        return string.Equals(value, first, StringComparison.Ordinal)
            || string.Equals(value, second, StringComparison.Ordinal)
            || string.Equals(value, third, StringComparison.Ordinal);
    }

    private static bool TryNextValue(string[] args, ref int index, string option, out string value, out string error)
    {
        if (index + 1 >= args.Length)
        {
            value = string.Empty;
            error = $"missing value for {option}";
            return false;
        }

        index++;
        value = args[index].Trim();
        error = string.Empty;
        return true;
    }

    private static bool IsHelp(string argument)
    {
        return IsOneOf(argument, "--help", "-h", "help");
    }

    private static bool IsSingleLine(string value)
    {
        return !value.AsSpan().ContainsAny('\n', '\r');
    }

    private static bool IsTableCell(string value)
    {
        return IsSingleLine(value) && !value.AsSpan().Contains('|');
    }

    private static bool IsTableScore(string value)
    {
        if (value.Length < MinScoreLength || value[^1] != ScoreNumerator || value[^DenominatorIndexFromEnd] != ScoreSlash)
        {
            return false;
        }

        var number = value[..^DenominatorIndexFromEnd];
        return decimal.TryParse(
            number,
            NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out var parsed)
            && parsed >= 0m
            && parsed <= MaxScore;
    }
}
