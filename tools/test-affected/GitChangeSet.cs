using System;
using System.Collections.Immutable;
using System.Diagnostics;

namespace TestAffected;

internal static class GitChangeSet
{
    private static readonly TimeSpan GitTimeout = TimeSpan.FromSeconds(30);

    internal static string? FindRoot()
    {
        var output = Run(Environment.CurrentDirectory, ["rev-parse", "--show-toplevel"]);
        if (string.IsNullOrWhiteSpace(output))
        {
            return null;
        }

        return output.Trim();
    }

    internal static ImmutableArray<RepoPath> ChangedPaths(string root, string baseRef, bool staged)
    {
        var paths = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);

        if (staged)
        {
            AddLines(paths, Run(root, ["diff", "--cached", "--name-only", "--diff-filter=ACMR"]));
        }
        else
        {
            var baseSha = MergeBase(root, baseRef);
            AddLines(paths, Run(root, ["diff", "--name-only", baseSha]));
            AddLines(paths, Run(root, ["ls-files", "--others", "--exclude-standard"]));
        }

        var result = ImmutableArray.CreateBuilder<RepoPath>(paths.Count);
        foreach (var path in paths)
        {
            result.Add(new RepoPath(path));
        }

        return result.ToImmutable();
    }

    private static string MergeBase(string root, string baseRef)
    {
        var mergeBase = Run(root, ["merge-base", baseRef, "HEAD"]);
        if (!string.IsNullOrWhiteSpace(mergeBase))
        {
            return mergeBase.Trim();
        }

        var head = Run(root, ["rev-parse", "HEAD"]);
        return string.IsNullOrWhiteSpace(head) ? "HEAD" : head.Trim();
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

    private static string? Run(string directory, string[] arguments)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "/usr/bin/git",
            WorkingDirectory = directory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        var result = Process.RunAndCaptureText(startInfo, GitTimeout);
        return result.ExitStatus.ExitCode is 0 ? result.StandardOutput : null;
    }
}
