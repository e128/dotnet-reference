using System;
using System.Globalization;

namespace PerfGate;

internal sealed class ToolOptions
{
    private const int OptionValueWidth = 2;

    internal const double DefaultAllocationThresholdPercent = 1.0;
    internal const double DefaultTimeThresholdPercent = 3.0;

    internal const string Usage = """
        usage: perf-gate compare --baseline PATH --results DIR [--runtime RID]
                                 [--alloc-threshold PERCENT] [--time-threshold PERCENT] [--json]
               perf-gate write-baseline --results DIR --output PATH [--runtime RID]
                                        [--commit SHA] [--timestamp ISO]
               perf-gate self-test

        compare exits 1 when allocation grows more than the threshold over the baseline.
        Time growth warns only. A runtime mismatch skips the time warning.
        """;

    internal GateCommand Command { get; set; }

    internal string BaselinePath { get; set; } = string.Empty;

    internal string ResultsDirectory { get; set; } = string.Empty;

    internal string OutputPath { get; set; } = string.Empty;

    internal string Runtime { get; set; } = string.Empty;

    internal string Commit { get; set; } = string.Empty;

    internal string RecordedAt { get; set; } = string.Empty;

    internal double AllocationThresholdPercent { get; set; } = DefaultAllocationThresholdPercent;

    internal double TimeWarningThresholdPercent { get; set; } = DefaultTimeThresholdPercent;

    internal bool Json { get; set; }

    internal bool Help { get; set; }

    internal static bool TryParse(string[] args, out ToolOptions? options, out string? error)
    {
        options = null;
        error = null;

        if (args.Length is 0)
        {
            error = Usage;
            return false;
        }

        if (string.Equals(args[0], "--help", StringComparison.Ordinal)
            || string.Equals(args[0], "-h", StringComparison.Ordinal))
        {
            options = new ToolOptions { Help = true };
            return true;
        }

        if (!TryResolveCommand(args[0], out var command, out error))
        {
            return false;
        }

        var parsed = new ToolOptions { Command = command };
        if (command is GateCommand.SelfTest)
        {
            options = parsed;
            return true;
        }

        if (!TryReadArguments(args, parsed, out error))
        {
            return false;
        }

        if (!Validate(parsed, out error))
        {
            return false;
        }

        options = parsed;
        return true;
    }

    private static bool TryResolveCommand(string text, out GateCommand command, out string? error)
    {
        error = null;
        switch (text)
        {
            case "compare":
                command = GateCommand.Compare;
                return true;
            case "write-baseline":
                command = GateCommand.WriteBaseline;
                return true;
            case "self-test":
                command = GateCommand.SelfTest;
                return true;
            default:
                command = GateCommand.Compare;
                error = $"Unknown command: {text}\n{Usage}";
                return false;
        }
    }

    private static bool TryReadArguments(string[] args, ToolOptions options, out string? error)
    {
        error = null;
        var index = 1;
        while (index < args.Length)
        {
            var argument = args[index];
            if (string.Equals(argument, "--json", StringComparison.Ordinal))
            {
                options.Json = true;
                index++;
                continue;
            }

            if (!IsValueOption(argument))
            {
                error = $"Unknown argument: {argument}\n{Usage}";
                return false;
            }

            if (index + 1 >= args.Length)
            {
                error = $"Missing value for {argument}\n{Usage}";
                return false;
            }

            if (!ApplyValue(options, argument, args[index + 1], out error))
            {
                return false;
            }

            index += OptionValueWidth;
        }

        return true;
    }

    private static bool IsValueOption(string argument)
    {
        return argument switch
        {
            "--baseline" => true,
            "--results" => true,
            "--output" => true,
            "--runtime" => true,
            "--commit" => true,
            "--timestamp" => true,
            "--alloc-threshold" => true,
            "--time-threshold" => true,
            _ => false,
        };
    }

    private static bool ApplyValue(ToolOptions options, string argument, string value, out string? error)
    {
        error = null;
        switch (argument)
        {
            case "--baseline":
                options.BaselinePath = value;
                return true;
            case "--results":
                options.ResultsDirectory = value;
                return true;
            case "--output":
                options.OutputPath = value;
                return true;
            case "--runtime":
                options.Runtime = value;
                return true;
            case "--commit":
                options.Commit = value;
                return true;
            case "--timestamp":
                options.RecordedAt = value;
                return true;
            case "--alloc-threshold":
            case "--time-threshold":
                return ApplyThreshold(options, argument, value, out error);
            default:
                error = $"Unknown argument: {argument}\n{Usage}";
                return false;
        }
    }

    private static bool ApplyThreshold(ToolOptions options, string argument, string value, out string? error)
    {
        if (!TryApplyThreshold(argument, value, out var threshold, out error))
        {
            return false;
        }

        if (string.Equals(argument, "--alloc-threshold", StringComparison.Ordinal))
        {
            options.AllocationThresholdPercent = threshold;
            return true;
        }

        options.TimeWarningThresholdPercent = threshold;
        return true;
    }

    private static bool TryApplyThreshold(string argument, string text, out double value, out string? error)
    {
        error = null;
        var parsed = double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value >= 0;
        if (parsed)
        {
            return true;
        }

        error = $"Invalid {argument}: {text}";
        return false;
    }

    private static bool Validate(ToolOptions options, out string? error)
    {
        error = null;
        return options.Command switch
        {
            GateCommand.Compare => ValidateCompare(options, out error),
            GateCommand.WriteBaseline => ValidateWriteBaseline(options, out error),
            GateCommand.SelfTest => true,
            _ => true,
        };
    }

    private static bool ValidateCompare(ToolOptions options, out string? error)
    {
        error = null;
        if (options.BaselinePath.Length is not 0 && options.ResultsDirectory.Length is not 0)
        {
            return true;
        }

        error = $"--baseline and --results are required.\n{Usage}";
        return false;
    }

    private static bool ValidateWriteBaseline(ToolOptions options, out string? error)
    {
        error = null;
        if (options.ResultsDirectory.Length is not 0 && options.OutputPath.Length is not 0)
        {
            return true;
        }

        error = $"--results and --output are required.\n{Usage}";
        return false;
    }
}
