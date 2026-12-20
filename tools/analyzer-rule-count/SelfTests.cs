using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace E128.Tools;

internal static class SelfTests
{
    private const int ReadCap = 150000;

    internal static async Task<IReadOnlyList<string>> RunAsync()
    {
        var failures = new List<string>();
        Check("off rule is reported", ["R1=off"], 1, failures);
        Check("none rule is accepted", ["R1=none"], 0, failures);
        Check("no line needs no report", [], 0, failures);
        CheckOptions(failures);
        await CheckBoundedReadAsync(failures).ConfigureAwait(false);
        return failures;
    }

    private static void Check(string name, string[] below, int expected, List<string> failures)
    {
        var count = new PackageRuleCount("P", "1.0.0", 1, 1, 1, 0, below.Length, below);
        var actual = RuleCountBuilder.SilentOffRules([count]).Count;
        if (actual == expected)
        {
            return;
        }

        failures.Add(string.Create(CultureInfo.InvariantCulture, $"FAIL {name}: expected {expected}, got {actual}"));
    }

    private static void CheckOptions(List<string> failures)
    {
        var options = ToolOptions.Parse(["--self-test"]);
        CheckTrue("self-test option is accepted", options.SelfTest, failures);
        CheckRejected("self-test rejects another option", ["--self-test", "--json"], failures);
        CheckRejected("self-test rejects the root option", ["--self-test", "--root", "path"], failures);
    }

    private static void CheckRejected(string name, string[] args, List<string> failures)
    {
        try
        {
            _ = ToolOptions.Parse(args);
        }
        catch (ArgumentException)
        {
            return;
        }

        failures.Add($"FAIL {name}: no error");
    }

    private static async Task CheckBoundedReadAsync(List<string> failures)
    {
        byte[] payload = [1, 2, 3, 4];
        await using (var source = new MemoryStream(payload))
        {
            var bytes = await BoundedHttpContentReader.ReadAsync(
                source,
                payload.Length,
                CancellationToken.None).ConfigureAwait(false);
            CheckTrue("bounded read accepts content at the cap", bytes.AsSpan().SequenceEqual(payload), failures);
        }

        await using (var source = new MemoryStream(new byte[ReadCap + 1]))
        {
            var rejected = false;
            try
            {
                _ = await BoundedHttpContentReader.ReadAsync(
                    source,
                    ReadCap,
                    CancellationToken.None).ConfigureAwait(false);
            }
            catch (InvalidOperationException)
            {
                rejected = true;
            }

            CheckTrue("bounded read rejects content over the cap", rejected, failures);
        }
    }

    private static void CheckTrue(string name, bool condition, List<string> failures)
    {
        if (condition)
        {
            return;
        }

        failures.Add($"FAIL {name}");
    }
}
