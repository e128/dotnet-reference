using System.Collections.Immutable;

namespace PrBody;

internal sealed record SelfTestReport(ImmutableArray<string> Details, int Passed, int Failed)
{
    internal bool Success => Failed is 0;
}
