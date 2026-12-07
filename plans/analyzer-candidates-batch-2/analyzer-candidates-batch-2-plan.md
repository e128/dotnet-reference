# Analyzer Candidates Batch 2 Plan

*Created: 2026-12-06T22:43:00Z*

Resolve all 16 open rows in
[lode/dotnet/analyzer-candidates/index.md](../../lode/dotnet/analyzer-candidates/index.md).
Seven rows ship a new rule, three change a shipped rule, two change the fixer
layer, one adds an architecture test, one is a consumer source fix, and two
close as documented skips. The batch reuses the shared helpers instead of
copying detection.

## Decision

- New rules are E128292 to E128298.
- A rule release row is added in the same commit as its descriptor, because
  RS2002 fails on an orphan row.
- A shared helper is extracted when the second consumer appears, so the first
  consumer proves the boundary.
- The consumer `TextRemovalRule` change is its own branch and gate, because
  `scripts/check.sh` cannot verify it.
- E128298 ships only if the consumer probe reports no sound code. Otherwise it
  closes with the probe evidence.

## Target IDs

| ID      | Title                                              | Category    |
| ------- | -------------------------------------------------- | ----------- |
| E128292 | Guard predicate returns true from catch            | Reliability |
| E128293 | Type is activated from a run-time name or bytes    | Security    |
| E128294 | gRPC detailed errors are enabled                   | Security    |
| E128295 | gRPC credentials are sent over a plaintext channel | Security    |
| E128296 | Cipher uses a literal or reused IV or nonce        | Security    |
| E128297 | Command action discards the exit code              | Reliability |
| E128298 | QuerySelectorAll materialization is redundant      | Performance |

## Phases

1. Register the plan, mark the rows `planned`, and move the await-receiver
   helper into `FixSyntax` with a source-shape test.
2. Narrow E128280 and E128076. Extract `TaskDelegateConversions` and
   `AngleSharpCollections` from the narrowed rules.
3. Ship E128297 and E128292.
4. Widen E128165, then ship E128296. Extract `ConstantSources` at the second
   consumer.
5. Ship E128293, then E128294 and E128295 with `GrpcTypes`.
6. Add the E128218 enum scaffold code fix.
7. Extract the Web registration and add the `ValidateOnBuild` architecture
   test.
8. Fix the consumer `TextRemovalRule` threshold on its own branch.
9. Probe consumer, then close the register, update docs, and release.

The task order lives in
[analyzer-candidates-batch-2-tasks.md](analyzer-candidates-batch-2-tasks.md).
The evidence and the disposition table live in
[analyzer-candidates-batch-2-context.md](analyzer-candidates-batch-2-context.md).

## Success Criteria

- `scripts/check.sh` passes.
- Every new rule has positive, negative, and gate tests.
- Every changed rule has a regression test and a catalog note.
- The E128218 fix has an accept test and a decline test.
- The architecture test fails against a temporary non-public constructor.
- The consumer probe reports no sound code, and the threshold change passes
  the consumer gate.
- All 16 rows are resolved in the register.

## Risks

- E128218 needs `Diagnostic.Properties` and a narrow rewrite. The fix declines
  every shape it cannot prove.
- gRPC and PQC types are absent from the default test references. Tests use
  synthetic stubs, and each rule gates at compilation start.
- E128297 overlaps E128280. E128280 exempts the `SetAction` argument so one
  line gets one report.
- E128076 narrowing changes shipped behavior. It removes false positives.
- The consumer type is `internal`, so no external caller breaks.
