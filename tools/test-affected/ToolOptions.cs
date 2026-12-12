using System.Collections.Immutable;

namespace TestAffected;

internal sealed class ToolOptions
{
    private const int ValueOptionLength = 2;

    private ToolOptions(
        string baseRef,
        bool staged,
        ImmutableArray<RepoPath> selected,
        bool json,
        bool strict,
        bool selfTest,
        bool showHelp)
    {
        BaseRef = baseRef;
        Staged = staged;
        Selected = selected;
        Json = json;
        Strict = strict;
        SelfTest = selfTest;
        ShowHelp = showHelp;
    }

    internal string BaseRef { get; }

    internal bool Staged { get; }

    internal ImmutableArray<RepoPath> Selected { get; }

    internal bool Json { get; }

    internal bool Strict { get; }

    internal bool SelfTest { get; }

    internal bool ShowHelp { get; }

    internal static string HelpText { get; } = """
        usage: test-affected [--base REF | --staged] [--paths a,b] [--strict] [--json] [--self-test]

        Select the test classes affected by a change set.

          --base REF     Compare against REF. Default: origin/main.
          --staged       Read the index against HEAD.
          --paths a,b    Use an explicit comma-separated path list.
          --strict       Fail when a source file has no test mapping.
          --json         Print classes, unmapped paths, and the fallback flag.
          --self-test    Run the mapping fixtures.
        """;

    internal static bool TryParse(string[] args, out ToolOptions? options, out string error)
    {
        options = null;
        error = string.Empty;
        var state = new ParseState();
        int consumed;
        for (var index = 0; index < args.Length; index += consumed)
        {
            if (!TryApply(args, index, state, out consumed, out error))
            {
                return false;
            }
        }

        if (state.Staged && !state.Paths.ToImmutable().IsEmpty)
        {
            error = "use --staged or --paths, not both";
            return false;
        }

        options = new ToolOptions(
            state.BaseRef,
            state.Staged,
            state.Paths.ToImmutable(),
            state.Json,
            state.Strict,
            state.SelfTest,
            state.ShowHelp);
        return true;
    }

    private static bool TryApply(
        string[] args,
        int index,
        ParseState state,
        out int consumed,
        out string error)
    {
        consumed = 1;
        if (TryApplyFlag(args[index], state))
        {
            error = string.Empty;
            return true;
        }

        return TryApplyValue(args, index, state, out consumed, out error);
    }

    private static bool TryApplyFlag(string arg, ParseState state)
    {
        switch (arg)
        {
            case "--staged":
                state.Staged = true;
                return true;
            case "--json":
                state.Json = true;
                return true;
            case "--strict":
                state.Strict = true;
                return true;
            case "--self-test":
                state.SelfTest = true;
                return true;
            case "--list":
            case "--dry-run":
                return true;
            case "--help":
            case "-h":
                state.ShowHelp = true;
                return true;
            default:
                return false;
        }
    }

    private static bool TryApplyValue(
        string[] args,
        int index,
        ParseState state,
        out int consumed,
        out string error)
    {
        consumed = 1;
        var arg = args[index];
        if (index + 1 >= args.Length)
        {
            error = $"{arg} needs a value";
            return false;
        }

        var value = args[index + 1];
        switch (arg)
        {
            case "--base":
                state.BaseRef = value;
                consumed = ValueOptionLength;
                error = string.Empty;
                return true;
            case "--paths":
                state.AddPaths(value);
                consumed = ValueOptionLength;
                error = string.Empty;
                return true;
            default:
                error = $"unknown option: {arg}";
                return false;
        }
    }
}
