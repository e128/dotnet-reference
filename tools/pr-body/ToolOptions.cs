namespace PrBody;

internal sealed class ToolOptions
{
    private const int ValueOptionLength = 2;

    private ToolOptions(string baseRef, string? outputPath, bool json, bool selfTest, bool showHelp)
    {
        BaseRef = baseRef;
        OutputPath = outputPath;
        Json = json;
        SelfTest = selfTest;
        ShowHelp = showHelp;
    }

    internal string BaseRef { get; }

    internal string? OutputPath { get; }

    internal bool Json { get; }

    internal bool SelfTest { get; }

    internal bool ShowHelp { get; }

    internal static string HelpText { get; } = """
        usage: pr-body [--base REF] [--output PATH] [--json] [--self-test]

        Write the pull request body skeleton and the changed-file inventory.

          --base REF     Compare against REF. Default: origin/main.
          --output PATH  Write the markdown to PATH and print the path.
          --json         Print one JSON object with the data and the markdown.
          --self-test    Run the renderer fixtures.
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

        options = new ToolOptions(state.BaseRef, state.OutputPath, state.Json, state.SelfTest, state.ShowHelp);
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
            case "--json":
                state.Json = true;
                return true;
            case "--self-test":
                state.SelfTest = true;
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
            case "--output":
                state.OutputPath = value;
                consumed = ValueOptionLength;
                error = string.Empty;
                return true;
            default:
                error = $"unknown option: {arg}";
                return false;
        }
    }
}
