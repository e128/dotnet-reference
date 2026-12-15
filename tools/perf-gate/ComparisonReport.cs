using System.Collections.Generic;
using System.Linq;

namespace PerfGate;

internal sealed class ComparisonReport
{
    internal string BaselineRuntime { get; init; } = string.Empty;

    internal string CurrentRuntime { get; init; } = string.Empty;

    internal bool RuntimeMatches { get; init; }

    internal double AllocationThresholdPercent { get; init; }

    internal double TimeWarningThresholdPercent { get; init; }

    internal IReadOnlyList<ComparisonRow> Rows { get; init; } = [];

    internal IReadOnlyList<string> MissingInCurrent { get; init; } = [];

    internal IReadOnlyList<string> NewInCurrent { get; init; } = [];

    internal bool Failed => MissingInCurrent.Count > 0 || Rows.Any(static row => row.AllocationRegression);

    internal bool HasTimeWarnings => Rows.Any(static row => row.TimeWarning);
}
