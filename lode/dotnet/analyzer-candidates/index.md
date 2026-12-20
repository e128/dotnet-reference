# Analyzer Candidates: Open Register
*Updated: 2026-12-20T22:00:16Z*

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
| Code fix misses invocation at shared span | E128015 and E128419 regression tests | 4/5 | new | No rule owns this pattern. When the fix expects an invocation, set `getInnermostNodeForTie: true`. |
| Direct SHAKE use in post-quantum code | `session friction` | 2/5 | skipped | Provider-backed post-quantum APIs already pass. No consumer makes direct SHAKE calls. Recheck when one does. See [FIPS rules](../analyzers/fips-rules.md). |
| Random-key `OrderBy` used as shuffle | `web sweep 2026-12-18` | 3/5 | candidate | Fix: rewrite `OrderBy` on `Random.Shared.Next` or `Guid.NewGuid` to `Shuffle()`. Zero local hits. |
| Per-element random loop builds an array or string | `web sweep 2026-12-18` | 3/5 | candidate | Fix: rewrite the loop to `GetItems`. Zero local hits. |
| Loop-invariant interpolation in an enumerable predicate | `web sweep 2026-12-18` | 3/5 | candidate | Fix: hoist the string into a local before the call. Zero local hits. |
| Collection initializer has no capacity for a known count | `web sweep 2026-12-18` | 3/5 | skipped | Four hits, all test fixtures. Collection expressions replace the shape. See [skipped-decisions-web-sweep-2026-12-18.md](skipped-decisions-web-sweep-2026-12-18.md). |
| Hex string from `Concat` over `ToString("x2")` | `web sweep 2026-12-18` | 3/5 | candidate | Fix: rewrite to `Convert.ToHexStringLower` or `Convert.ToHexString`. Zero local hits. |
| JSON payload read as a string before deserialize | `web sweep 2026-12-18` | 3/5 | candidate | Fix: use a stream overload or `GetFromJsonAsync`. E128227 owns the `HttpContent` read. Zero local hits. |
| `lock` wraps only a concurrent collection call | `web sweep 2026-12-18` | 3/5 | candidate | Fix: remove the lock statement. Zero local hits. |
| `PasswordSignInAsync` passes `lockoutOnFailure: false` | `web sweep 2026-12-18` | 3/5 | skipped | No ASP.NET Identity consumer. Recheck when one appears. See [skipped-decisions-web-sweep-2026-12-18.md](skipped-decisions-web-sweep-2026-12-18.md). |
| `Tensor<T>` arithmetic reassignment inside a loop | `web sweep 2026-12-18` | 3/5 | candidate | Fix: rewrite to the compound operator. Zero local hits. |
| Pinned `GCHandle` without a typed handle | `web sweep 2026-12-18` | 3/5 | candidate | Fix: rewrite to `PinnedGCHandle<T>`. Zero local hits. |
| Manual `ConcurrentDictionary` retry loop | `web sweep 2026-12-18` | 3/5 | candidate | Fix: use `AddOrUpdate` or `GetOrAdd`. Zero local hits. |
| `MemoryPool<byte>` owner disposed without zeroing | `web sweep 2026-12-18` | 3/5 | candidate | Fix: widen E128110 and insert the zero call. Zero local hits. |
| Parallel body mutates a non-concurrent collection | `web sweep 2026-12-18` | 3/5 | candidate | No fix. Zero local hits. |
| Chaos strategy added with no guard | `web sweep 2026-12-18` | 2/5 | skipped | Guard policy is app-owned and the guard check reports false positives. See [skipped-decisions-web-sweep-2026-12-18.md](skipped-decisions-web-sweep-2026-12-18.md). |
| Custom type in interpolation lacks `ISpanFormattable` | `web sweep 2026-12-18` | 2/5 | skipped | No hot-path evidence, no fix, and message formatting is noise. See [skipped-decisions-web-sweep-2026-12-18.md](skipped-decisions-web-sweep-2026-12-18.md). |
| Unbounded `BlockingCollection<T>` | `web sweep 2026-12-18` | 3/5 | candidate | No fix. Widen E128216. Zero local hits. |
| `ReadOnlySequence<T>` copied with `ToArray()` | `web sweep 2026-12-18` | 3/5 | candidate | No fix. Zero local hits. |
| Retry `ShouldHandle` covers a non-transient outcome | `web sweep 2026-12-18` | 3/5 | skipped | Retry policy depends on the endpoint. HCR041 and HCR043 own unsafe retry. See [skipped-decisions-web-sweep-2026-12-18.md](skipped-decisions-web-sweep-2026-12-18.md). |
| `Task.WhenAny` drain loop over a mutable list | `web sweep 2026-12-20` | 3/5 | candidate | Fix: rewrite to `Task.WhenEach`. E128066 reports the `Remove` line. Zero local hits. |
| `Dictionary.TryGetValue` then indexer write | `web sweep 2026-12-20` | 3/5 | candidate | Fix: rewrite to `CollectionsMarshal.GetValueRefOrAddDefault`. Zero local hits. |
| Documented ASP.NET Core middleware order violation | `web sweep 2026-12-20` | 3/5 | candidate | Fix: reorder adjacent calls only. ASP0001 owns `UseAuthorization` before `UseRouting`. Zero local hits. |
| Authorization policy checks `scope` with `RequireClaim` | `web sweep 2026-12-20` | 3/5 | candidate | No fix. Report only literal claim type and value. Zero local hits. |
| `IFormFile` metadata decides upload validation | `web sweep 2026-12-20` | 3/5 | candidate | No fix. Report only when no content inspection exists. Zero local hits. |
| `IFormFile.FileName` used as a storage path segment | `web sweep 2026-12-20` | 3/5 | candidate | No fix. Use an app-generated name. Zero local hits. |
| Configuration-bound option property type lacks a configuration TypeConverter | `session fix 2026-12-20` | 4/5 | new | Flag options property types the binder cannot convert, such as `ByteSize`. Use a bindable primitive and map to the domain type. See [telemetry-hotpath-perf-fixes-2026-12-20.md](telemetry-hotpath-perf-fixes-2026-12-20.md). |
| Timeout `CancellationTokenSource` not linked to the caller token | `session fix 2026-12-20` | 3/5 | new | Report an unlinked timeout source token reaching an awaited call. See [telemetry-hotpath-perf-fixes-2026-12-20.md](telemetry-hotpath-perf-fixes-2026-12-20.md). |
| Unfiltered cancellation catch outside a loop returns a fallback | `session fix 2026-12-20` | 4/5 | new | Widen E128368 past loop scope. Report when a method takes a token and the catch neither rethrows nor checks the caller token. See [telemetry-hotpath-perf-fixes-2026-12-20.md](telemetry-hotpath-perf-fixes-2026-12-20.md). |
| Benchmark body constructs a target with side-effecting setup | `session fix 2026-12-20` | 3/5 | new | Report `new T(...)` in a `[Benchmark]` method. Report when `T` is source-declared and the constructor runs process or file setup. See [telemetry-hotpath-perf-fixes-2026-12-20.md](telemetry-hotpath-perf-fixes-2026-12-20.md). |
| Benchmark shares mutable fixture state across operations without reset | `session fix 2026-12-20` | 2/5 | new | Cataloged only. Static detection cannot separate intentional stateful benchmarks from a leaked cache. See [telemetry-hotpath-perf-fixes-2026-12-20.md](telemetry-hotpath-perf-fixes-2026-12-20.md). |
| Independent network awaits run serially when no result dependency exists | `session fix 2026-12-20` | 2/5 | new | Cataloged only. Start both tasks before awaiting and await both. Static independence is noisy because ordering and rate limits can be intentional. See [telemetry-hotpath-perf-fixes-2026-12-20.md](telemetry-hotpath-perf-fixes-2026-12-20.md). |
| Async fast path ignores a canceled token | `session fix 2026-12-20` | 3/5 | new | Report a token-taking path with an early free-slot return. Fixer inserts `ThrowIfCancellationRequested`. See [telemetry-hotpath-hardening-fixes-2026-12-20.md](telemetry-hotpath-hardening-fixes-2026-12-20.md). |
| Shared cache file written in place instead of temp and atomic commit | `session fix 2026-12-20` | 4/5 | new | Report an in-place write. Require a temp file and `AtomicFile.Commit`. Fixer rewrites the create and serialize pair. See [telemetry-hotpath-hardening-fixes-2026-12-20.md](telemetry-hotpath-hardening-fixes-2026-12-20.md). |
| Faulted single-flight entry stays in the map | `session fix 2026-12-20` | 3/5 | new | Report a `ConcurrentDictionary` task entry completed with an exception and not removed. Fixer inserts `TryRemove` before `TrySetException`. See [telemetry-hotpath-hardening-fixes-2026-12-20.md](telemetry-hotpath-hardening-fixes-2026-12-20.md). |
| Linear `LinkedList<T>.Remove(value)` on an unbounded waiter list | `session fix 2026-12-20` | 3/5 | new | Report `Remove(value)` on an unbounded field-backed list whose `AddLast` result is discarded. Fixer stores the node handle. See [telemetry-hotpath-hardening-fixes-2026-12-20.md](telemetry-hotpath-hardening-fixes-2026-12-20.md). |
| Negated cancellation catch filter conflicts with the RCS1236 filter | `session friction 2026-12-20` | 3/5 | new | E128100 forbids `when (!token.IsCancellationRequested)`, and RCS1236 rejects the body guard. Fixer calls a shared `ThrowIfCallerCanceled` helper. See [telemetry-hotpath-friction-fixes-2026-12-20.md](telemetry-hotpath-friction-fixes-2026-12-20.md). |
| Cache decorator persists a fallback verdict after a judge failure | `session fix 2026-12-20` | 2/5 | new | Cataloged only. Static detection cannot tell a deliberate fallback verdict from a transient failure result. See [telemetry-hotpath-hardening-fixes-2026-12-20.md](telemetry-hotpath-hardening-fixes-2026-12-20.md). |
| Shared resilience rejection charged to per-host failure state | `session fix 2026-12-20` | 2/5 | new | Cataloged only. Proving the resilience breaker is shared needs cross-configuration dataflow. See [telemetry-hotpath-hardening-fixes-2026-12-20.md](telemetry-hotpath-hardening-fixes-2026-12-20.md). |
| Custom async gate accepts a non-positive capacity or threshold | `session fix 2026-12-20` | 2/5 | new | Cataloged only. E128040 owns framework limits. Widen it to user-defined gate constructors on a second site. See [telemetry-hotpath-hardening-fixes-2026-12-20.md](telemetry-hotpath-hardening-fixes-2026-12-20.md). |

The rows sourced from `web sweep 2026-12-18` come from
[web-article-sweep-2026-12-18.md](web-article-sweep-2026-12-18.md).
The six rows sourced from `web sweep 2026-12-20` come from
[web-article-sweep-2026-12-20.md](web-article-sweep-2026-12-20.md).
The rows sourced from `session fix 2026-12-20` and `session friction 2026-12-20` come from
[telemetry-hotpath-perf-fixes-2026-12-20.md](telemetry-hotpath-perf-fixes-2026-12-20.md),
[telemetry-hotpath-hardening-fixes-2026-12-20.md](telemetry-hotpath-hardening-fixes-2026-12-20.md),
and [telemetry-hotpath-friction-fixes-2026-12-20.md](telemetry-hotpath-friction-fixes-2026-12-20.md).

## Web Article Sweep, 2026-12-20

Twenty-one articles from 2026-02-14 to 2026-12-18 yielded six open
candidates and no implemented rules. The sources, detection shapes, probe
evidence, and declined shapes live in
[web-article-sweep-2026-12-20.md](web-article-sweep-2026-12-20.md).

## Web Article Sweep, 2026-12-19

Fifteen articles from 2025-01-28 to 2026-11-24 yielded eight shapes. All eight
are implemented in source: E128415 to E128420, the E128015 fix correction, and
the E128255 widening. The package version is 3.39.0. The sources, detection
shapes, and declined shapes live in
[web-article-sweep-2026-12-19.md](web-article-sweep-2026-12-19.md).

## Web Article Sweep, 2026-12-18

Twenty articles yielded 22 open candidates and fourteen code fix shapes. The
2026-12-18 review planned four rows in `analyzer-web-sweep-2026-12-18`. They
shipped in release 3.38.0 as E128413, E128414, and the E128227, E128135, and
E128255 widenings. The review held thirteen as `candidate` and declined five.
The sources, detection shapes, widenings, owned shapes, and declined shapes
live in [web-article-sweep-2026-12-18.md](web-article-sweep-2026-12-18.md).

Closed sweep notes from earlier runs moved to
[catalog-history.md](catalog-history.md).

## Tier 2 Candidates

A Tier 2 shape clears the score bar and waits for a real defect in review. The
register table marks such a row with the `candidate` status.

## Skipped Decisions

A skipped row keeps the `analyzer-review-miner` agent from reporting the same
idea twice. The reason and the evidence for every skipped row live in
[skipped-decisions.md](skipped-decisions.md). That file holds the net11 shapes
declined on 2026-11-13 alongside the earlier decisions.

## Working The Register

1. Read this file, [catalog.md](catalog.md),
   [reviewed-sources.md](reviewed-sources.md), and
   [skipped-decisions.md](skipped-decisions.md) before you scout, so a settled
   decision or a reviewed page is not repeated.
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
- [reviewed-sources.md](reviewed-sources.md): git-tracked pages reviewed by web sweeps, with hosts and status
- [web-article-sweep-2026-12-18.md](web-article-sweep-2026-12-18.md): 2026-12-18 web article read, 22 open candidates and fourteen code fix shapes
- [web-article-sweep-2026-12-19.md](web-article-sweep-2026-12-19.md): 2026-12-19 web article read, eight implemented shapes and six new rules
- [web-article-sweep-2026-12-20.md](web-article-sweep-2026-12-20.md): 2026-12-20 web article read, six open candidates and the probe evidence
- [telemetry-hotpath-perf-fixes-2026-12-20.md](telemetry-hotpath-perf-fixes-2026-12-20.md): 2026-12-20 telemetry hot-path perf candidates 1 to 6, with four detailed shapes and two cataloged shapes
- [telemetry-hotpath-hardening-fixes-2026-12-20.md](telemetry-hotpath-hardening-fixes-2026-12-20.md): 2026-12-20 telemetry hot-path hardening candidates 7 to 10, 12, 13, and 14
- [telemetry-hotpath-friction-fixes-2026-12-20.md](telemetry-hotpath-friction-fixes-2026-12-20.md): 2026-12-20 telemetry hot-path friction candidate 11
- [codeanalyzer-harvest-2026-12-16.md](codeanalyzer-harvest-2026-12-16.md): 2026-12-16 CodeAnalyzer read, E128379 to E128398, and skipped shapes
- [giorgi-performance-sweep-2026-12-17.md](giorgi-performance-sweep-2026-12-17.md): 2026-12-17 DuckDB.NET performance series read, twelve shipped rules, three widenings, and the owned-shape map
- [redos-sweep-2026-11-27.md](redos-sweep-2026-11-27.md): 2026-11-27 ReDoS read, whose five rules ship as E128264 to E128268
- [session-fix-prevention.md](session-fix-prevention.md): 2026-12-01 session fix read, whose foreign semantic model shape ships as E128269
- [skipped-decisions.md](skipped-decisions.md): every declined shape and its reason
- [skipped-decisions-2026-12-18.md](skipped-decisions-2026-12-18.md): 2026-12-18 declines for E128049 and E128093
- [skipped-decisions-2026-11.md](skipped-decisions-2026-11.md): November 2026 declines for E128252 and two sweep shapes
- [skipped-decisions-web-sweep-2026-12-18.md](skipped-decisions-web-sweep-2026-12-18.md): 2026-12-18 web sweep declines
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
- [meridian-zeroalloc-port-review-2026-12-10.md](meridian-zeroalloc-port-review-2026-12-10.md): 2026-12-10 read of Meridian 0.8.0 and ZeroAlloc 1.13.2, with twenty port candidates and the owned-shape map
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

### Captured: Register a console logging provider in every CLI. Add no file sink. (1/3): score pending
> **Key**: `register-a-console-logging-provider-in-every-cli-add-no-file-`
> **Class**: `design`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Register a console logging provider in every CLI. Add no file sink.
> **Why**: A missing provider discards every structured failure, and a file sink fills the owner's disk.
> **Source**: `correction 2026-12-09T13:05:13Z`, occurrence 1 of 3

### Captured: Raise a warning-severity IDE diagnostic in .editorconfig to error, then fix every finding (1/3): score pending
> **Key**: `raise-a-warning-severity-ide-diagnostic-in-editorconfig-to-er`
> **Class**: `design`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Raise a warning-severity IDE diagnostic in .editorconfig to error, then fix every finding
> **Why**: The repo blanket policy is error for analyzer diagnostics. A warning IDE row silently weakens the gate
> **Source**: `correction 2026-12-14T03:37:08Z`, occurrence 1 of 3

### Captured: A style option's severity suffix overrides the paired dotnet_diagnostic severity row in a build (1/3): score pending
> **Key**: `a-style-option-s-severity-suffix-overrides-the-paired-dotnet-`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: A style option's severity suffix overrides the paired dotnet_diagnostic severity row in a build
> **Why**: A promoted error row beside a suffixed style option is inert. IDE0039 and IDE0071 stayed at suggestion until the option was made unsigned. Removing the suffix surfaced six and one real sites
> **Source**: `correction 2026-12-13T00:46:23Z`, occurrence 1 of 3

### Captured: Record each plan fix pattern that an E128 analyzer can detect in the shared analyzer-candidates register in the same turn (1/3): score pending
> **Key**: `record-each-plan-fix-pattern-that-an-e128-analyzer-can-detect`
> **Class**: `design`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Record each plan fix pattern that an E128 analyzer can detect in the shared analyzer-candidates register in the same turn
> **Why**: AGENTS.md Analyzer Feedback and Mechanize Repetition make candidate capture continuous, so deferring loses the shape and repeats hand fixes
> **Source**: `correction 2026-12-20T18:54:40Z`, occurrence 1 of 3

### Captured: Cache only a real successful result, and write shared cache files through a temp file with an atomic commit (1/3): score pending
> **Key**: `cache-only-a-real-successful-result-and-write-shared-cache-fi`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Cache only a real successful result, and write shared cache files through a temp file with an atomic commit
> **Why**: A degraded fallback value cached as a real verdict makes a transient failure permanent. Truncating a shared cache before serialization lets cancellation or a concurrent writer destroy every entry
> **Source**: `correction 2026-12-20T21:01:57Z`, occurrence 1 of 3

### Captured: Give one config option one limit and one owner (1/3): score pending
> **Key**: `give-one-config-option-one-limit-and-one-owner`
> **Class**: `design`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Give one config option one limit and one owner
> **Why**: A dual-purpose cap silently couples unrelated tuning axes and makes the option name hide one role
> **Source**: `correction 2026-12-20T21:15:16Z`, occurrence 1 of 3
