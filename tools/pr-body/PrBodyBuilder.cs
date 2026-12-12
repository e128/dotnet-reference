using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace PrBody;

internal static class PrBodyBuilder
{
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(30);

    internal static string? FindRoot()
    {
        var output = Run(Environment.CurrentDirectory, "/usr/bin/git", ["rev-parse", "--show-toplevel"]);
        if (string.IsNullOrWhiteSpace(output))
        {
            return null;
        }

        return output.Trim();
    }

    internal static PrBodyData Build(string root, string baseRef)
    {
        var branch = Run(root, "/usr/bin/git", ["branch", "--show-current"])?.Trim() ?? "unknown";
        var baseSha = MergeBase(root, baseRef);
        var commits = ReadCommits(root, baseSha);
        var files = ReadFiles(root, baseSha);
        var gates = ReadGates(root, baseSha);
        return new PrBodyData(branch, baseSha, commits, files, gates);
    }

    private static string MergeBase(string root, string baseRef)
    {
        var mergeBase = Run(root, "/usr/bin/git", ["merge-base", baseRef, "HEAD"]);
        if (!string.IsNullOrWhiteSpace(mergeBase))
        {
            return mergeBase.Trim();
        }

        var head = Run(root, "/usr/bin/git", ["rev-parse", "HEAD"]);
        return string.IsNullOrWhiteSpace(head) ? "HEAD" : head.Trim();
    }

    private static ImmutableArray<CommitInfo> ReadCommits(string root, string baseSha)
    {
        var output = Run(root, "/usr/bin/git", ["log", "--format=%h%x09%s", $"{baseSha}..HEAD"]);
        var commits = ImmutableArray.CreateBuilder<CommitInfo>();
        if (output is null)
        {
            return [];
        }

        foreach (var range in output.AsSpan().Split('\n'))
        {
            var line = output.AsSpan()[range].Trim();
            if (line.IsEmpty)
            {
                continue;
            }

            var text = line.ToString();
            var tab = text.AsSpan().IndexOf('\t');
            commits.Add(tab < 0
                ? new CommitInfo(text, string.Empty)
                : new CommitInfo(text[..tab], text[(tab + 1)..]));
        }

        return commits.ToImmutable();
    }

    private static ImmutableArray<ChangedFile> ReadFiles(string root, string baseSha)
    {
        var paths = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
        AddLines(paths, Run(root, "/usr/bin/git", ["diff", "--name-only", baseSha]));
        AddLines(paths, Run(root, "/usr/bin/git", ["ls-files", "--others", "--exclude-standard"]));

        var files = ImmutableArray.CreateBuilder<ChangedFile>(paths.Count);
        foreach (var path in paths)
        {
            files.Add(new ChangedFile(path, FileGroups.Classify(path)));
        }

        return [.. files.OrderBy(static file => FileGroups.Rank(file.Group))
            .ThenBy(static file => file.Location, StringComparer.Ordinal)];
    }

    private static ImmutableArray<string> ReadGates(string root, string baseSha)
    {
        var script = Path.Combine(root, "scripts", "internal", "gate-plan.sh");
        if (!File.Exists(script))
        {
            return [];
        }

        var output = Run(root, "/bin/bash", [script, "--base", baseSha, "--json"]);
        if (output is null)
        {
            return [];
        }

        using var document = JsonDocument.Parse(output);
        if (!document.RootElement.TryGetProperty("gates", out var gates) ||
            gates.ValueKind is not JsonValueKind.Array)
        {
            return [];
        }

        var result = ImmutableArray.CreateBuilder<string>();
        foreach (var gate in gates.EnumerateArray())
        {
            if (gate.GetString() is { } value)
            {
                result.Add(value);
            }
        }

        return result.ToImmutable();
    }

    private static void AddLines(ImmutableHashSet<string>.Builder paths, string? output)
    {
        if (output is null)
        {
            return;
        }

        foreach (var range in output.AsSpan().Split('\n'))
        {
            var line = output.AsSpan()[range].Trim();
            if (!line.IsEmpty)
            {
                _ = paths.Add(line.ToString());
            }
        }
    }

    private static string? Run(string root, string executable, string[] arguments)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        var result = Process.RunAndCaptureText(startInfo, CommandTimeout);
        return result.ExitStatus.ExitCode is 0 ? result.StandardOutput : null;
    }
}
