using System;
using System.Collections.Immutable;

namespace PackageAlign;

internal sealed class ToolOptions
{
    private static readonly ImmutableHashSet<string> Commands =
        ImmutableHashSet.Create(StringComparer.Ordinal, "check", "fix", "self-test");

    private static readonly ImmutableHashSet<string> HelpNames =
        ImmutableHashSet.Create(StringComparer.Ordinal, "--help", "-h", "help");

    private ToolOptions(
        string command,
        ImmutableArray<string> targets,
        bool json,
        bool dryRun,
        bool showHelp)
    {
        Command = command;
        Targets = targets;
        Json = json;
        DryRun = dryRun;
        ShowHelp = showHelp;
    }

    internal string Command { get; }

    internal ImmutableArray<string> Targets { get; }

    internal bool Json { get; }

    internal bool DryRun { get; }

    internal bool ShowHelp { get; }

    internal static string HelpText { get; } = """
        usage: package-align check [--json] [TARGET...]
               package-align fix [--dry-run] [--json] [TARGET...]
               package-align self-test

        check   Report version drift in Directory.Packages.props files.
        fix     Rewrite drifted versions to the highest version in the group.
        TARGET  A Directory.Packages.props file or a directory to scan.
                Default: the current directory. Hidden directories are skipped.

        --json     Print structured output.
        --dry-run  With fix, print the changes without writing.
        """;

    internal static ToolOptions? TryParse(string[] args, out string error)
    {
        error = string.Empty;
        if (args.Length is 0)
        {
            return new ToolOptions("check", [], json: false, dryRun: false, showHelp: false);
        }

        if (IsHelp(args[0]))
        {
            return new ToolOptions("help", [], json: false, dryRun: false, showHelp: true);
        }

        var command = args[0];
        if (!IsCommand(command))
        {
            error = $"unknown command: {command}";
            return null;
        }

        var targets = ImmutableArray.CreateBuilder<string>();
        var json = false;
        var dryRun = false;

        for (var index = 1; index < args.Length; index++)
        {
            if (!TryApply(args[index], targets, ref json, ref dryRun, out var help, out error))
            {
                return null;
            }

            if (help)
            {
                return new ToolOptions("help", [], json: false, dryRun: false, showHelp: true);
            }
        }

        if (dryRun && !string.Equals(command, "fix", StringComparison.Ordinal))
        {
            error = "--dry-run is valid only with fix";
            return null;
        }

        return new ToolOptions(command, targets.ToImmutable(), json, dryRun, showHelp: false);
    }

    private static bool TryApply(
        string argument,
        ImmutableArray<string>.Builder targets,
        ref bool json,
        ref bool dryRun,
        out bool help,
        out string error)
    {
        help = false;
        error = string.Empty;

        if (string.Equals(argument, "--json", StringComparison.Ordinal))
        {
            json = true;
            return true;
        }

        if (string.Equals(argument, "--dry-run", StringComparison.Ordinal))
        {
            dryRun = true;
            return true;
        }

        if (string.Equals(argument, "--help", StringComparison.Ordinal)
            || string.Equals(argument, "-h", StringComparison.Ordinal))
        {
            help = true;
            return true;
        }

        if (argument.StartsWith('-', StringComparison.Ordinal))
        {
            error = $"unknown option: {argument}";
            return false;
        }

        targets.Add(argument);
        return true;
    }

    private static bool IsCommand(string value) => Commands.Contains(value);

    private static bool IsHelp(string value) => HelpNames.Contains(value);
}
