# Analyzer Candidates: Open Register
*Updated: 2026-12-05T18:51:45Z*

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
| E128076 requires `.ToList()` on a `QuerySelectorAll` loop whose result is a snapshot | `session friction` | 2/5 | new | Frequency 1, gap 0, expressibility 1, value 0. A probe on AngleSharp 1.11.0 removes two `<p>` elements inside a `foreach` over `Document.QuerySelectorAll("p")`, and the collection still reports `Length` 2. The row above records the same snapshot behavior. Only `document.All` and `GetElementsByTagName` are live. The rule flags sound code and forces the allocation the sweep row calls unnecessary. Decide whether to narrow E128076 to the live collections or retire it. Seen in the lode audit on 2026-12-05. |
| Sonar S6585 rejects a custom `DateTime` format literal that renders a culture-invariant ISO-8601 stamp | `session friction` | 2/5 | new | Frequency 1, gap 0, expressibility 1, value 0. S6585 already owns the shape, and the `s` standard specifier plus a literal `Z` produces the same text, so the workaround beats a suppression. Decide whether to keep the workaround or tune S6585. Seen in build-time-hotspots on 2026-11-26. |
| A `bool` guard predicate returns `true` from its `catch` block | `vuln checklist` | 3/5 | new | Frequency 0, gap 1, expressibility 1, value 1. The method name carries the guard contract, so the rule reads `Is`, `Has`, `Can`, `Allow`, `Validate`, and their siblings. No code fix, because the safe answer depends on the caller. |
| Type activated from a run-time name or bytes | `vuln checklist` | 3/5 | new | Frequency 0, gap 1, expressibility 1, value 1. Waits for a defect site. |
| E128218 code fix scaffolds an enum and transition method from the reported co-write cluster | `session friction` | 3/5 | new | Frequency 1, gap 0, expressibility 1, value 1. The rule ships at `error` with no fix because state names are domain decisions. A scaffold that derives candidate names from the bool members, emits the enum, and rewrites the co-write body into one transition removes the mechanical part and leaves the author to name the states. Seen while converting four clusters on 2026-11-29. |
| A fix substitutes a `SyntaxFactory.AwaitExpression` for a member access receiver with no parentheses | `session fix` | 3/5 | new | Frequency 1, gap 1, expressibility 1, value 0. The parent exists only in the run-time tree, and `AsyncSiblingCodeFixHelper.ParenthesizeAwaitIfReceiver` is internal, so no package fix can wrap safely. Hold. Re-score when a fifth await-building site skips the helper, and add a repository test instead of a package rule. See [session-fix-prevention.md](session-fix-prevention.md). |
| A `.ToList()` used only to enumerate-and-remove over a live `QuerySelectorAll` result | `text-audit-ablation sweep` | 3/5 | new | Frequency 1, gap 1, expressibility 1, value 0. `QuerySelectorAll` returns a static `NodeList`, and the enumerate-remove pattern allocates a `List` only to mutate it. Prefer a descendant walk, or snapshot only when a mutation is genuinely needed. Seen in the sanitizer-workflow sweep on 2026-12-04. |
| A `TextRemovalRule` whose text-match threshold is not a required parameter | `text-audit-ablation sweep` | 3/5 | new | Frequency 1, gap 1, expressibility 1, value 0. A missing length guard removes short fragments that collide with real content. A required threshold on the type moves the guard from prose to the constructor. Seen in the sanitizer-workflow sweep on 2026-12-04. |
| `SetAction` receives a `Task`-returning lambda whose exit code stays 0 | `text-audit-ablation sweep` | 3/5 | new | Frequency 0, gap 1, expressibility 1, value 1. A failed action still returns exit 0, so a caller reads success from a broken run. Decidable at the `SetAction` call site. Seen in cli-patterns on 2026-12-04. |
| A DI-registered type carries a non-public explicit constructor | `text-audit-ablation sweep` | 3/5 | new | Frequency 0, gap 1, expressibility 1, value 1. The container resolves public constructors only, and S3059 is `none`, so an `internal Name(` constructor throws at resolve time with no build error. An analyzer cannot see the registration list, so an architecture test that builds the real provider with `ValidateOnBuild` owns the shape. Seen in the rules-tier sweep on 2026-12-04. |
| Direct SHAKE use in post-quantum code | `session friction` | 2/5 | skipped | Provider-backed post-quantum APIs already pass. No consumer makes direct SHAKE calls. Recheck when one does. See [FIPS rules](../analyzers/fips-rules.md). |
| CA1508 and E128221 reject the obvious read of a union case | `session friction` | 2/5 | new | Frequency 1, gap 0, expressibility 1, value 0. A positive `is` pattern and a switch arm both trip CA1508 as dead code over an exhaustive union, and a cast trips E128221. The `is not` guard reads sound code and needs no suppression. Decide whether CA1508 should exempt a switch over a closed union. Seen in watch-dedupe-and-tooling-hygiene on 2026-12-05. |

## Disposable Union State

A union field that holds a disposable state value must implement the full
`IDisposable` pattern on the base type. IDISP003 requires disposing the previous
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
- [consumer-harvest-2026-12-05.md](consumer-harvest-2026-12-05.md): 2026-12-05 consumer read, five open shapes and four declines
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
> **Why**: The user's own follow-ups must sort in the same list as fetched work, so a stream that only ingests external sources drops the items the user cares most about
> **Source**: `correction 2026-12-05T18:51:45Z`, occurrence 1 of 3
