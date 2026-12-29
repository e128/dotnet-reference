using System;
using System.Collections.Frozen;
using System.Collections.Generic;

namespace CandidateRegister;

internal sealed class AddParseState
{
    private static readonly FrozenSet<string> ValueOptions = FrozenSet.ToFrozenSet(
        ["--section", "--pattern", "--source", "--score", "--status", "--notes",
            "--why", "--class", "--lang", "--file", "--root"],
        StringComparer.Ordinal);

    private static readonly FrozenSet<string> Switches = FrozenSet.ToFrozenSet(
        ["--json", "--dry-run", "--force"],
        StringComparer.Ordinal);

    private readonly Dictionary<string, string> _options = [with(StringComparer.Ordinal)];

    internal static bool IsValueOption(string option) => ValueOptions.Contains(option);

    internal static bool IsSwitch(string option) => Switches.Contains(option);

    internal void Set(string option, string value)
    {
        _options[option] = value;
    }

    internal AddValues ToValues()
    {
        return new AddValues(
            Value("--section"),
            Value("--pattern"),
            Value("--source"),
            Value("--score"),
            Value("--status"),
            Value("--notes"),
            Value("--why"),
            Value("--class", "design"),
            Value("--lang", "cs"),
            Value("--file", "(none)"));
    }

    internal AddFlags ToFlags()
    {
        return new AddFlags(_options.GetValueOrDefault("--root"), Json: _options.ContainsKey("--json"),
            DryRun: _options.ContainsKey("--dry-run"), Force: _options.ContainsKey("--force"));
    }

    private string Value(string option, string fallback = "")
    {
        return _options.GetValueOrDefault(option, fallback);
    }
}
