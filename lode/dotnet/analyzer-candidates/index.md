# Analyzer Candidates: Open Register
*Updated: 2026-12-17T18:02:49Z*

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
| E128103 flags a named HttpClient resolve whose registration lives in another compilation | `client triage pugworks` | 3/5 | new | `e128_registered_services` covers DI types across assemblies, but named `IHttpClientFactory.CreateClient(name)` resolves have no cross-compilation escape, so `AddOllamaAiServices` in a sibling assembly forces a suppression. Candidate: extend the option with `HttpClient:name` entries, or count an `AddHttpClient(name, ...)` call in a referenced assembly. Frequency 1, coverage gap 1, expressibility 1, value 0. |
| E128049 accepts any suppression justification without verifying the claimed arm | `client triage pugworks` | 3/5 | new | Four of five E128049 suppressions in pugworks claim HttpClientFactory or JSON union reflection that the code no longer does. A widening could verify an attributed type against an `AddHttpClient<T>` call or `[JsonPolymorphic]`/`[JsonDerivedType]`, and flag a stale justification. Frequency 1, coverage gap 1, expressibility 1, value 0. |
| Direct SHAKE use in post-quantum code | `session friction` | 2/5 | skipped | Provider-backed post-quantum APIs already pass. No consumer makes direct SHAKE calls. Recheck when one does. See [FIPS rules](../analyzers/fips-rules.md). |
| E128093 reports a synchronous helper whose only caller chain ends in a synchronous-only contract | `client triage pugworks` | 3/5 | new | Five pugworks suppressions sit in plain synchronous helpers. The caller chain ends in `BaseExporter<Activity>.Export`, an override with no async sibling. `AsyncContractGuard` exempts the override itself but not its helpers. The helpers cannot become async without changing the contract above them, so the report has no remedy. A widening could walk one level of callers, or accept a documented caller-contract comment. Frequency 1, coverage gap 1, expressibility 0, value 1. |
| E128157 flags a content hash comparison when one parameter name carries an expected prefix | `session friction` | 3/5 | new | `string.Equals(current.ContentHash, expectedContentHash, StringComparison.Ordinal)` reports because the weak-word check returns `expected` for the prefixed name while the other operand returns `hash`, so the both-hash exemption misses it. The rule remark says a plain content hash stays silent, and this compare is a store key check, not a forgery check. Candidate: skip when both operands resolve to hash words, or treat compound prefixes as hash when the suffix is a hash word. Frequency 1, coverage gap 1, expressibility 1, value 0. |

Two rows closed on 2026-12-14 as widenings of shipped rules. E128340 declines
its fix when a parameter reference would not compile against a span. E128152
exempts a fixed static array and a claim-once walk. Both records moved to
[catalog.md](catalog.md).

No open row remains from the 2026-12-07 consumer sweep. The E128107
`MagicConstantEcho` false positive was narrowed in place, and the E128220 fixer
adds the missing arms. Both are recorded in [catalog.md](catalog.md).

The 2026-12-10 Meridian and ZeroAlloc read shipped all twenty port candidates.
Nineteen are new E128 rules from E128327 to E128345. The twentieth extends
E128192 with the raw `GetBuffer` escape. The sweep file carries the
score, the owner check, and the port notes:
[meridian-zeroalloc-port-review-2026-12-10.md](meridian-zeroalloc-port-review-2026-12-10.md).

## Session Friction, 2026-12-07

Three findings from the consumer solution-wide sweep, recorded here so the next session does not re-derive them.

**E128220 fixer output fails its own gate.** Closed on 2026-12-07. The fixer replaces a discard arm with `null =>` and stops there, so a switch that was exhaustive only because of the discard reports CS8509. It adds an arm for each missing case type before the null arm, and its title names the SS019 conflict. The consumer repository resolves SS019 with a per-file severity override in `.editorconfig`, the same way the six product-code union switches already do.

**E128107 and E128108 severities disagree across repositories.** The rule
defaults are Info for E128107 and Warning for E128108, and
`AnalyzerReleases.Shipped.md` agrees with both. This repository keeps both at
suggestion in `.globalconfig`, so `format.sh` never applies the delete fix
without review. The analyzer README states that choice for this repository and
is correct. The consumer repository pins both to error, and `dotnet format` reports findings
there that `build` does not. The divergence lives in each consumer's
`.globalconfig`, so it is a configuration fact, not a documentation defect.

**The comma-separated `--diagnostics` contract in `format.nu` was a no-op.** `dotnet format` takes space-separated ids, so a comma list matched nothing and the apply pass silently fixed zero files. The shim now splits the value before it builds the argument list.

## IDE Error Sweep, 2026-12-07

`jb inspectcode --swea` and the Roslyn Navigator `get_diagnostics` read report
error-level findings on a clean `dotnet build`. None of them is an analyzer
candidate, because the compiler or a shipped rule already owns each shape.

- The `union` syntax reports ten `CSharpErrors`, five `CS8509`, and five
  `IDE0072` findings. Both tools carry a parser that predates the union
  syntax. See [Rider Solution Analysis](../../infrastructure/rider-solution-analysis.md).
- The three `RegisterSyntaxNodeAction(..., syntaxKinds)` calls in
  `MetadataTypes.cs` report a generic-constraint error. The analyzer project
  builds with zero errors at the 5.9 base pin and at a 5.12 pin, so the
  finding is a tool inference defect.
- `WebAppTests` reports `CS0051` in the navigator. `Program` is internal and
  the Web project grants `InternalsVisibleTo` to the test assembly. A rule for
  this shape would fire on every test class that takes an internal fixture.
- A union switch that ends in a discard or `var` arm is E128220. The compiler
  reports `CS8509` for a missing case type. The compiler owns both shapes.

## Disposable Union State

A union field that holds a disposable state value must implement the full
`IDisposable` pattern on the base type. E128193 requires disposing the previous
field value before reassignment, and S3881 and CA2215 require the template
method once the base implements `IDisposable`. A mutable collection member on a
state record trips E128177, so the seen-file set is a `FrozenSet`.

## Repository Harvest, 2026-12-15

A benchmark and code review pass over this repository produced nine shapes. The
top three ship as E128376, E128377, and E128378. The BatchFixer widening ships
inside E128269. The remaining shapes stay unregistered until a real defect
repeats: a bind before a syntax gate, a subtree rescan, an unguarded statement
edit, an unsynchronized singleton collection, and a capturing cache factory.

## CodeAnalyzer Harvest, 2026-12-16

A read of the CodeAnalyzer suite shipped E128379 to E128398 and two fixers.
Two shapes stay skipped or owned, and four widenings stay open. See
[codeanalyzer-harvest-2026-12-16.md](codeanalyzer-harvest-2026-12-16.md).

## Giorgi .NET Performance Sweep, 2026-12-17

A read of the six-part DuckDB.NET performance series produced fifteen
candidates. Twelve ship as E128399 to E128410, and three widen E128084, E128207,
and E128217. No row remains open. See
[giorgi-performance-sweep-2026-12-17.md](giorgi-performance-sweep-2026-12-17.md).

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
- [codeanalyzer-harvest-2026-12-16.md](codeanalyzer-harvest-2026-12-16.md): 2026-12-16 CodeAnalyzer read, E128379 to E128398, skipped shapes, and open widenings
- [giorgi-performance-sweep-2026-12-17.md](giorgi-performance-sweep-2026-12-17.md): 2026-12-17 DuckDB.NET performance series read, twelve shipped rules, three widenings, and the owned-shape map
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
> **Why**: The repo blanket policy is error for analyzer diagnostics; a warning IDE row silently weakens the gate
> **Source**: `correction 2026-12-14T03:37:08Z`, occurrence 1 of 3

### Captured: A style option's severity suffix overrides the paired dotnet_diagnostic severity row in a build (1/3): score pending
> **Key**: `a-style-option-s-severity-suffix-overrides-the-paired-dotnet-`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: A style option's severity suffix overrides the paired dotnet_diagnostic severity row in a build
> **Why**: A promoted error row beside a suffixed style option is inert: IDE0039 and IDE0071 stayed at suggestion until the option was made unsigned, and removing the suffix surfaced six and one real sites
> **Source**: `correction 2026-12-13T00:46:23Z`, occurrence 1 of 3
