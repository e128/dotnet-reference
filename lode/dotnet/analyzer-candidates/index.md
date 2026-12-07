# Analyzer Candidates: Open Register
*Updated: 2026-12-07T16:06:40Z*

One register for every open analyzer candidate, whichever repository noticed it.
A candidate enters at status `new`, carries a four-dimension score, and leaves
only when a rule ships or a session closes the decision as `skipped`. The
shipped rules live in [catalog.md](catalog.md), and every declined shape lives
in [skipped-decisions.md](skipped-decisions.md).

Writers: the `analyzer-review-miner` agent, a session in a consumer repository,
and any session in this repository.

## Schema

Each row: `Pattern | Source | Score | Status | Notes`.

| Status    | Meaning                                                      |
| --------- | ------------------------------------------------------------ |
| new       | discovered and scored, not yet planned                       |
| planned   | owned by an active plan                                      |
| skipped   | evaluated and declined, with the reason in the skipped file  |
| candidate | Tier 2 shape that clears the bar and waits for a real defect |

The four dimensions are frequency (0-2), coverage gap (0-1), expressibility
(0-1), and value (0-1). A total of 3 or more is RECOMMEND. The dimension
definitions live in the `analyzer-review-miner` agent definition.

## Open Candidates

Each source guide or checklist that seeded a shipped rule keeps its own sweep
file, listed under Related. A shape that already has an owner stays out of this
table, and so does a shape that an installed rule reports. A per-call
`new JsonSerializerOptions()` is CA1869, and an `object` lock target is MA0158.
The declined shapes sit in [skipped-decisions.md](skipped-decisions.md).

| Pattern | Source | Score | Status | Notes |
|---------|--------|-------|--------|-------|
| Direct SHAKE use in post-quantum code | `session friction` | 2/5 | skipped | Provider-backed post-quantum APIs already pass. No consumer makes direct SHAKE calls. Recheck when one does. See [FIPS rules](../analyzers/fips-rules.md). |
| E128217 code fixer: add `in`, update the call sites to pass `in`, and skip an async method | `session friction` | 4/5 | new | E128217 ships no fixer. Its advice is illegal in an async method (CS1988), and a hand fix that adds `in` trips MA0209, which demands `in` at every call site, including expression arguments that cannot take one. The analyzer must skip an async method outright, not just the fixer, because its only remedy does not compile there. Evidence: consumer fixed the sync sites with `in` at `src/Harvest/Media/ImageOptimizer.cs`, and still reports five async false positives at `src/Harvest/Extraction/Cleaning/ImageDownloader.cs`, `src/Harvest/IO/MimeContentDecoder.cs`, `src/Harvest/Indexing/FileIngestionOrchestrator.cs`, and `src/Example/Converters/MhtmlToHtmlConverter.cs`. |
| E128162 exempts a member group passed to an assertion helper | `session friction` | 3/5 | new | A test that proves post-dispose behavior writes `Assert.ThrowsAsync<ObjectDisposedException>(factory.GetConnectionAsync)` and `Record.Exception(session.Dispose)`. E128162 reports both, although the test is correct. It already exempts a read inside a lambda, so the member-group form is the gap. IDE0200 demands exactly that member-group form, so the two rules trap the same line: the lambda trips IDE0200, and the member group trips E128162. Evidence: consumer `tests/Harvest.Tests/Storage/ConnectionFactoryTests.cs` and `tests/Harvest.Tests/Query/QuerySessionTests.cs`. |
| E128107 `MagicConstantEcho` false-positives on a pure mapping function | `session friction` | 4/5 | new | The condition fires when every assertion's literal also appears as a `return <literal>` in the called method, so any pure function that maps inputs to constant outputs is flagged even though the test asserts its observable contract. consumer reports 89 findings, most of them sound: `FormatDetector` across 20 inputs, `GetMimeType` for png/jpeg/heic/webp/unknown, `ToBraveParam` for day/week/month/year, and the `CosineSimilarity` zero and one sentinels. Fix: exempt a literal returned on a discriminating branch guarded by a comparison on the argument, or restrict the condition to a single-statement production body. |

## Session Friction, 2026-12-07

Three findings from the consumer solution-wide sweep, recorded here so the next session does not re-derive them.

**E128220 fixer output fails its own gate.** The fixer replaces a discard arm with `null =>` and stops there. A switch that was exhaustive only because of the discard then reports CS8509, and SS019 demands a default label on the result. consumer resolves SS019 with a per-file severity override in `.editorconfig`, the same way the six product-code union switches already do. The fixer should enumerate the missing union cases before it appends the null arm, and its message should name the SS019 conflict.

**E128107 and E128108 severities disagree with the rule documentation.** `AnalyzerReleases.Shipped.md` records both at Info, and the E128107 and E128108 section of the analyzer README says consumer keeps both at suggestion. `consumer/.globalconfig` pins both to error, and `dotnet build` does not report them, so a clean build stays green while `dotnet format --verify-no-changes` reports 89 findings. consumer keeps both at error by decision on 2026-12-07, so the README line is the stale half.

**The comma-separated `--diagnostics` contract in `format.nu` was a no-op.** `dotnet format` takes space-separated ids, so a comma list matched nothing and the apply pass silently fixed zero files. The shim now splits the value before it builds the argument list.

## Disposable Union State

A union field that holds a disposable state value must implement the full
`IDisposable` pattern on the base type. E128193 requires disposing the previous
field value before reassignment, and S3881 and CA2215 require the template
method once the base implements `IDisposable`. A mutable collection member on a
state record trips E128177, so the seen-file set is a `FrozenSet`.

## Tier 2 Candidates

A Tier 2 shape clears the score bar and waits for a real defect in review. The
register table marks such a row with the `candidate` status. No row holds that
status.

## Skipped Decisions

A skipped row keeps the `analyzer-review-miner` agent from reporting the same
idea twice. The reason and the evidence for every skipped row live in
[skipped-decisions.md](skipped-decisions.md). That file holds the net11 shapes
declined on 2026-11-13 alongside the earlier decisions.

## Working The Register

1. Read this file, [catalog.md](catalog.md), and
   [skipped-decisions.md](skipped-decisions.md) before you scout, so a settled
   decision is not suggested again.
2. Check the installed rule sets and the C# compiler before you score a
   candidate. A shape that already reports as a build error is not a candidate.
3. Append the row, then add a detail section when the score is 3 or more. A
   sweep with more than three open shapes gets its own file, like
   [net11-conversion-sweep.md](net11-conversion-sweep.md).
4. Take the next free rule ID from `AnalyzerReleases.Shipped.md` and
   `AnalyzerReleases.Unshipped.md` in `src/E128.Analyzers`.
5. Move the row to [catalog.md](catalog.md) when the rule ships, and delete the
   detail section here.

## Related

- [catalog.md](catalog.md): settled rules and the shipped release table
- [redos-sweep-2026-11-27.md](redos-sweep-2026-11-27.md): 2026-11-27 ReDoS read, whose five rules ship as E128264 to E128268
- [session-fix-prevention.md](session-fix-prevention.md): 2026-12-01 session fix read, whose foreign semantic model shape ships as E128269
- [skipped-decisions.md](skipped-decisions.md): every declined shape and its reason
- [pooling-sweep-2026-12-02.md](pooling-sweep-2026-12-02.md): 2026-12-02 pool, stack, and span read, with E128270 and E128271 shipped
- [guidance-reads.md](guidance-reads.md): each read of the two guidance documents
- [net11-conversion-sweep.md](net11-conversion-sweep.md): closed .NET 11 conversion sweep, five shipped rules
- [slopwatch-sweep.md](slopwatch-sweep.md): 2026-11-18 slopwatch read, every shape shipped or declined
- [async-sweep.md](async-sweep.md): closed async fire-and-forget sweep
- [unsafe-sweep.md](unsafe-sweep.md): 2026-11-25 unsafe code read, every shape shipped
- [consumer-review-sweep.md](consumer-review-sweep.md): 2026-11-27 consumer read, three shipped shapes and a closed E128033 gap
- [consumer-harvest-2026-12-05.md](consumer-harvest-2026-12-05.md): 2026-12-05 consumer read, five shipped shapes and four declines
- [dotnetarium-sweep-2026-12-06.md](dotnetarium-sweep-2026-12-06.md): 2026-12-06 Dotnetarium 2.x read, four open rows and the owned-shape map
- [vulnerability-sweep-2026-11-27.md](vulnerability-sweep-2026-11-27.md): 2026-11-27 security checklist read, with two open rows and the owned-shape map
- [external-sweep.md](external-sweep.md): closed 2026-11-05 external rule-set sweep
- [performance-sweep.md](performance-sweep.md): closed twenty-practice performance sweep
- [capture-ledger.md](capture-ledger.md): corrections captured before a score

### Captured: Strip unsupported markup tags such as link= before plain rendering, and route prompts to the status stream (1/3): score pending
> **Key**: `strip-unsupported-markup-tags-such-as-link-before-plain-rende`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Strip unsupported markup tags such as link= before plain rendering, and route prompts to the status stream
> **Why**: An unsupported tag leaks literal markup to a pipe, and a prompt on stdout corrupts the redirected result
> **Source**: `correction 2026-12-03T15:51:07Z`, occurrence 1 of 3

### Captured: Keep the null-permitting branch explicit when inverting a guard over a nullable comparison (1/3): score pending
> **Key**: `keep-the-null-permitting-branch-explicit-when-inverting-a-gua`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Keep the null-permitting branch explicit when inverting a guard over a nullable comparison
> **Why**: Inverting length > max to length <= max turns a null Content-Length into a failure, because a lifted comparison is false for null
> **Source**: `correction 2026-12-05T13:09:13Z`, occurrence 1 of 3

### Captured: Delete cache and judgement state keyed by a content hash only when no other stored file still carries that hash (1/3): score pending
> **Key**: `delete-cache-and-judgement-state-keyed-by-a-content-hash-only`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Delete cache and judgement state keyed by a content hash only when no other stored file still carries that hash
> **Why**: Two exact copies share one classification. Deleting the copy pruned the shared entry and left the keeper unclassified and unjudged
> **Source**: `correction 2026-12-05T16:26:34Z`, occurrence 1 of 3

### Captured: A triage stream carries a local manual-capture source beside its fetched providers (1/3): score pending
> **Key**: `a-triage-stream-carries-a-local-manual-capture-source-beside-`
> **Class**: `design`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: A triage stream carries a local manual-capture source beside its fetched providers
> **Why**: The caller's own follow-ups must sort with fetched work, so an external-only stream drops them
> **Source**: `correction 2026-12-05T18:51:45Z`, occurrence 1 of 3
