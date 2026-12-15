using System.Collections.Generic;
using System.Globalization;

namespace PerfGate;

internal sealed class SelfTestReport
{
    internal int Passed { get; init; }

    internal int Failed { get; init; }

    internal IReadOnlyList<string> Failures { get; init; } = [];

    internal string Summary => string.Create(
        CultureInfo.InvariantCulture,
        $"perf-gate self-test: {Passed} passed, {Failed} failed");
}
