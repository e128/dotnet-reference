using System.Collections.Generic;
using System.Globalization;

namespace E128.Tools;

internal static class SelfTests
{
    internal static IReadOnlyList<string> Run()
    {
        var failures = new List<string>();
        Check("off rule is reported", ["R1=off"], 1, failures);
        Check("none rule is accepted", ["R1=none"], 0, failures);
        Check("no line needs no report", [], 0, failures);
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
}
