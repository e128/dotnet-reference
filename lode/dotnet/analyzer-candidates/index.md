# Analyzer Candidates: Open Register
*Updated: 2026-11-30T03:16:53Z*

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

The BlazingFastDotnet guide is the same source that seeded the shipped
performance rules. Every shape it lists that already has an owner stays out of
this table. The declined shapes sit in
[skipped-decisions.md](skipped-decisions.md).

The element-wise `Add` and `Multiply` shapes from the 2026-11-17 guidance read
ship as E128255. See [catalog.md](catalog.md).
`ByteSizeType.Is` matches the type by simple name, so a namespace move does not
break the E128080 exemption.

The body-read shape shipped as E128227. See [catalog.md](catalog.md).
The token-validation flag shape shipped as E128228. See [catalog.md](catalog.md).
The JSON enumerator shape closed as skipped, because the enumerator releases no
resource. See [skipped-decisions.md](skipped-decisions.md).

The slopwatch read on 2026-11-18 added one recommended shape and two Tier 2
shapes, and all three ship as E128232, E128236, and E128237. The rule source,
the verdict for all seven rules, and the declined project-file shapes live in
[slopwatch-sweep.md](slopwatch-sweep.md).

The dynamic keyword ban ships as E128232. See [catalog.md](catalog.md).

The first candidate entered on 2026-11-20, from a rename recorded in a consumer
repository. The naming-conventions-sweep plan renamed `FetchCommands` to
`FetchOperations` because the plural collided with the real `FetchCommand`
type in the same namespace. The sweep recorded the shape as captured here and
never wrote the row.

The BlazingFastDotnet performance pass on 2026-11-25 shipped its one candidate
as E128253. See [catalog.md](catalog.md) and the detection shape in
[rule-details-performance-equality.md](../analyzers/rule-details-performance-equality.md).

The unsafe best-practices read on 2026-11-25 scored six shapes. Every one
shipped: three inside E128112, E128125, and E128129 on the same day, then
E128254 for the static readonly write, and E128260 and E128261 for the retained
memory read and the padded struct copy. The defect list and the shipped fixes
live in [unsafe-sweep.md](unsafe-sweep.md).

The second BlazingFastDotnet performance pass on 2026-11-25 added three shapes.
Two duplicated an installed rule and left the register. A per-call
`new JsonSerializerOptions()` is CA1869, and an `object` lock target is MA0158.
The `IHttpContextAccessor` rule shipped as E128262.

The consumer review read on 2026-11-27 scored three shapes. All three shipped:
E128256, E128257, and E128258. The same read found a detection gap in E128033,
which the batch closed. See
[consumer-review-sweep.md](consumer-review-sweep.md).

The analyzer-candidates-batch plan on 2026-11-27 shipped every remaining row
from the four reads above, plus the plural twin name shape as E128259. The open
table below holds only the shapes that still wait.

The vulnerability checklist sweep on 2026-11-27 mapped two security checklists
to the installed rule sets. It added three rows. The path containment prefix
shape shipped as E128263, so two rows remain. See
[vulnerability-sweep-2026-11-27.md](vulnerability-sweep-2026-11-27.md).

The ReDoS sweep on 2026-11-27 mapped a regex denial-of-service checklist to the
installed rules. A constant pattern reaches E128013, E128014, and E128011
through the E128123 funnel, so only a non-constant pattern escapes. The sweep
added four pattern rows, one detection gap in E128014, and the three security
shapes the earlier checklist left open. The security batch shipped them as
E128264 to E128268 and widened E128013 and E128014. See
[redos-sweep-2026-11-27.md](redos-sweep-2026-11-27.md).

| Pattern | Source | Score | Status | Notes |
|---------|--------|-------|--------|-------|
| Sonar S6585 rejects a custom `DateTime` format literal that renders a culture-invariant ISO-8601 stamp | `session friction` | 2/5 | new | Frequency 1, gap 0, expressibility 1, value 0. S6585 already owns the shape, and the `s` standard specifier plus a literal `Z` produces the same text, so the workaround beats a suppression. Decide whether to keep the workaround or tune S6585. Seen in build-time-hotspots on 2026-11-26. |
| A whole-compilation duplicate code detector analyzer with an extract shared code fixer | `session idea` | 2/5 | new | Frequency 0, gap 1, expressibility 0, value 1. Roslyn shows an analyzer one declaration at a time. Duplicate detection needs a whole-compilation fragment registry. The fix needs a cross type extract method refactor. The 2026-11-26 duplication audit in plans/TECH_DEBT_AUDIT.md found the repeated shapes here are mostly conventional boilerplate, so the rule would be noisy. The alternative shape is an offline dup scan script in scripts/. |
| A `bool` guard predicate returns `true` from its `catch` block | `vuln checklist` | 3/5 | new | Frequency 0, gap 1, expressibility 1, value 1. The method name carries the guard contract, so the rule reads `Is`, `Has`, `Can`, `Allow`, `Validate`, and their siblings. No code fix, because the safe answer depends on the caller. |
| Type activated from a run-time name or bytes | `vuln checklist` | 3/5 | new | Frequency 0, gap 1, expressibility 1, value 1. Waits for a defect site. |
| E128045 flags a single-file tool whose whole output is a JSON document | `session friction` | 2/5 | new | Frequency 1, gap 0, expressibility 1, value 0. A tool has no container and no terminal writer, and `ITerminalWriter` would drag `src/Example.Rendering` into a process that prints one JSON body. The ask is a narrow exemption for a machine-readable tool, not a new rule. Seen in the file-based-apps probe on 2026-11-27. |
| E128218 code fix scaffolds an enum and transition method from the reported co-write cluster | `session friction` | 3/5 | new | Frequency 1, gap 0, expressibility 1, value 1. The rule ships at `error` with no fix because state names are domain decisions. A scaffold that derives candidate names from the bool members, emits the enum, and rewrites the co-write body into one transition removes the mechanical part and leaves the author to name the states. Seen while converting four clusters on 2026-11-29. |

### Session capture: lifecycle and nullable state (2026-11-29)

The `explicit-state-machines` plan in consumer converted four implicit state machines: `FileSystemWatcherAdapter` (nullable watch plus a disposed bool, with a nested resource class), `SynthesizeViewModel` (a watching bool plus a disposed bool), `GalleryViewModel` (a running bool plus a cancel bool), and `ClashFinding` (nullable verdict plus a bool inside it). Every build was clean of E128218 before the change, so the rule missed all four.

The four misses shipped as an E128218 widening. The widened rule reports a two-member bool pair, a separate-site lifecycle pair, a nullable union, and a nullable member beside a lifecycle bool. It also reads `Interlocked.CompareExchange`, `Unsafe.AsRef`, `Unsafe.As`, `ref` local aliases, and `ref` returns. The detector families, the contract, and the remaining limits live in [implicit-state-machine-rule.md](../implicit-state-machine-rule.md). The code fix scaffold stays open.

The 2026-11-29 fix pass also closed two open defect rows. E128014 reads an escaped literal as an atom, so a markdown-link atomic group and a repeated group that ends in `\)` stay silent. It also compares two classes by membership, so a disjoint class pair stays silent. E128263 accepts a guarded `+=` separator append, a guarded separator conditional, and a parameter whose callers pass a safe root. The detection shapes live in [rule-details-reliability.md](../analyzers/rule-details-reliability.md) and [rule-details-candidates-batch.md](../analyzers/rule-details-candidates-batch.md).

The conversions also exposed a Roslyn dispose interaction worth a note. A union field that holds a disposable state value must implement the full `IDisposable` pattern on the base type: IDISP003 requires disposing the previous field value before reassignment, and S3881 and CA2215 require the template method once the base implements `IDisposable`. A mutable collection member on a state record trips E128177, so the seen-file set is a `FrozenSet`.

## Tier 2 Candidates

A Tier 2 shape clears the score bar and waits for a real defect in review. The
register table marks such a row with the `candidate` status. No row holds that
status today.

## Skipped Decisions

A skipped row keeps `/analyzer` from reporting the same idea twice. The reason
and the evidence for every skipped row live in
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
- [skipped-decisions.md](skipped-decisions.md): every declined shape and its reason
- [guidance-reads.md](guidance-reads.md): each read of the two guidance documents
- [net11-conversion-sweep.md](net11-conversion-sweep.md): closed .NET 11 conversion sweep, five shipped rules
- [slopwatch-sweep.md](slopwatch-sweep.md): 2026-11-18 slopwatch read, every shape shipped or declined
- [async-sweep.md](async-sweep.md): closed async fire-and-forget sweep
- [unsafe-sweep.md](unsafe-sweep.md): 2026-11-25 unsafe code read, every shape shipped
- [consumer-review-sweep.md](consumer-review-sweep.md): 2026-11-27 consumer read, three shipped shapes and a closed E128033 gap
- [vulnerability-sweep-2026-11-27.md](vulnerability-sweep-2026-11-27.md): 2026-11-27 security checklist read, with two open rows and the owned-shape map
- [external-sweep.md](external-sweep.md): closed 2026-11-05 external rule-set sweep
- [performance-sweep.md](performance-sweep.md): closed twenty-practice performance sweep
- [capture-ledger.md](capture-ledger.md): corrections captured before a score

### Captured: After a plan shrinks a shared test fixture, run every test class that reads it, not only the class the plan's acceptance rows name (1/3): score pending
> **Key**: `after-a-plan-shrinks-a-shared-test-fixture-run-every-test-cla`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: After a plan shrinks a shared test fixture, run every test class that reads it, not only the class the plan's acceptance rows name
> **Why**: Hardening caught CycleDetectionTests.AllAssemblies_MatchExpectedCount asserting 16 against a 15-entry fixture; Refine ran only ProjectBoundaryTests and the renderer classes, so a red test survived four phases
> **Source**: `correction 2026-11-30T03:16:53Z`, occurrence 1 of 3
