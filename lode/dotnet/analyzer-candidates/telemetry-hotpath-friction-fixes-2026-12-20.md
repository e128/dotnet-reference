# Telemetry Hotpath Friction Candidates
*Updated: 2026-12-20T22:00:16Z*

This read captures the analyzer friction from the Hardening phases of the
`telemetry-hotpath-perf` plan on 2026-12-20. Perf candidates live in
[telemetry-hotpath-perf-fixes-2026-12-20.md](telemetry-hotpath-perf-fixes-2026-12-20.md).
Hardening candidates live in
[telemetry-hotpath-hardening-fixes-2026-12-20.md](telemetry-hotpath-hardening-fixes-2026-12-20.md).

## Verdict

| # | Shape | Score | Disposition |
| - | ----- | ----- | ----------- |
| 11 | Negated cancellation catch filter conflicts with the RCS1236 filter | 3/5 | new, friction |

Each score is frequency (0-2), coverage gap (0-1), expressibility (0-1), and value (0-1).

## Candidate 11: Negated Cancellation Catch Filter Conflicts With RCS1236

**Score**: 3/5. Frequency 0, coverage gap 1, expressibility 1, value 1.

During Hardening, `ImageDownloader` and `YouTubeTranscriptService` needed to propagate
caller cancellation and return a fallback only for a timeout. The catch filter
`when (!cancellationToken.IsCancellationRequested)` produced an E128100 error that advises
an unconditional rethrow. Moving the check into the catch body produced an RCS1236 error
that demands an exception filter. The filter E128100 forbids is the filter RCS1236
requires. The two sites call a private `ThrowIfCallerCanceled` helper that uses
`ExceptionDispatchInfo.Capture(ex).Throw()`, which hides the check from both rules.

**Before**:
```csharp
catch (TaskCanceledException ex)
{
    if (cancellationToken.IsCancellationRequested)
    {
        ExceptionDispatchInfo.Capture(ex).Throw();
    }

    return null;
}
```

**After**:
```csharp
catch (TaskCanceledException ex)
{
    ThrowIfCallerCanceled(ex, cancellationToken);
    return null;
}
```

**Why not covered**: E128100 owns the negated filter shape and RCS1236 owns the body-guard
shape. Their fixes contradict each other on this pattern, so the code lands on a helper
both rules ignore.

**Analyzer and fixer sketch**: For `catch (T) when (!token.IsCancellationRequested)` where
`T` is a cancellation exception and `token` links to a timeout source, offer a fix that
replaces the filter with a caller-token rethrow helper call. Update the E128100 message so
it does not claim an unconditional rethrow when a linked timeout token exists. Consider a
shared `Cancellation.ThrowIfCallerCanceled` helper, because the two private copies match.

**Evidence**: `src/Harvest/Extraction/Cleaning/ImageDownloader.cs` and
`src/Harvest/YouTube/YouTubeTranscriptService.cs` `ThrowIfCallerCanceled`. The build
errored at 2026-12-20T21:13Z in the telemetry-hotpath-perf session.

**Source**: `session friction 2026-12-20` (telemetry-hotpath-perf Hardening).

## Related

- [index.md](index.md): open candidate rows
- [telemetry-hotpath-perf-fixes-2026-12-20.md](telemetry-hotpath-perf-fixes-2026-12-20.md): perf candidates 1 to 6
- [telemetry-hotpath-hardening-fixes-2026-12-20.md](telemetry-hotpath-hardening-fixes-2026-12-20.md): Hardening candidates 7 to 10, 12, 13, and 14
- [catalog.md](catalog.md): shipped rules
- [skipped-decisions.md](skipped-decisions.md): declined shapes
