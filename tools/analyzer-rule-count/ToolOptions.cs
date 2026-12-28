using System;
using System.IO;

namespace E128.Tools;

internal sealed class ToolOptions
{
    private ToolOptions()
    {
    }

    internal string Root { get; private init; } = string.Empty;

    internal bool Json { get; private init; }

    internal bool Check { get; private init; }

    internal bool Release { get; private init; }

    internal bool ShowHelp { get; private init; }

    internal bool SelfTest { get; private init; }

    internal static string HelpText =>
        "Usage: rule-count.sh [--json] [--check] [--release] [--self-test] [--root PATH]" + Environment.NewLine +
        "  Report root analyzer policy counts, per package in Directory.Packages.props." + Environment.NewLine +
        "  --json      Machine-readable output." + Environment.NewLine +
        "  --check     Exit 1 when an off-by-default rule has no severity line or an analyzer fails to load." + Environment.NewLine +
        "  --release   Print id, category, and severity for every locally built rule." + Environment.NewLine +
        "  --self-test Run the built-in self-tests. This option takes no other argument.";

    internal static ToolOptions Parse(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        var state = new ParseState { Root = Directory.GetCurrentDirectory() };
        var index = 0;
        while (index < args.Length)
        {
            index = ParseArgument(args, index, state);
        }

        if (state.Release && state.Check)
        {
            throw new ArgumentException("--release is exclusive with --check", nameof(args));
        }

        if (state.SelfTest && args.Length is not 1)
        {
            throw new ArgumentException("--self-test takes no other argument", nameof(args));
        }

        return new ToolOptions
        {
            Root = Path.GetFullPath(state.Root),
            Json = state.Json,
            Check = state.Check,
            Release = state.Release,
            ShowHelp = state.ShowHelp,
            SelfTest = state.SelfTest,
        };
    }

    private static int ParseArgument(string[] args, int index, ParseState state)
    {
        var next = index + 1;
        switch (args[index])
        {
            case "--root":
                state.Root = RequiredValue(args, next, "--root");
                return next + 1;
            case "--json":
                state.Json = true;
                return next;
            case "--check":
                state.Check = true;
                return next;
            case "--release":
                state.Release = true;
                return next;
            case "--self-test":
                state.SelfTest = true;
                return next;
            case "--help":
            case "-h":
                state.ShowHelp = true;
                return next;
            default:
                throw new ArgumentException($"Unknown argument: {args[index]}", nameof(args));
        }
    }

    private static string RequiredValue(string[] args, int index, string flag)
    {
        if (index >= args.Length || args[index].Length is 0)
        {
            throw new ArgumentException($"{flag} needs a value", nameof(args));
        }

        return args[index];
    }
}
