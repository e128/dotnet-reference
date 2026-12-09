# Agent Hardening Plan
*Updated: 2026-12-08T18:54:59Z*

Close the gap between the compile-time gate and semantic defects in the
analyzer package. The build already rejects slop that fails to compile. It does
not reject a wrong-but-compiling analyzer or fixer. This plan makes behavior
fail loudly, closes the escape hatches around the gate, and adds a regression
net that covers all rules at once.

The findings and evidence live in
[agent-hardening-context.md](agent-hardening-context.md). The task checklist
lives in [agent-hardening-tasks.md](agent-hardening-tasks.md).

## Scope

In scope: the eight roadmap themes from the 2026-12-08 audit. Those are the
fixer test contract, pull request CI, missing gates, guard hooks, release
metadata, the behavior net, structural invariants, instruction debt, and the
deeper test techniques.

Out of scope: TLA+, Lean, and Z3 adoption. The evidence for that rejection is in
the context file. Full mutation testing on every pull request is also out of
scope.

## Success Criteria

| Criterion | Measure | Owner task |
| --- | --- | --- |
| High-risk fixers reject compiler warnings | Canonical accept cases run at `Warnings`, ratchet list recorded | P1-1 |
| Every pull request gets a hosted check | Seeded failing PR goes red | P1-3 |
| Every local gate also runs in CI | Gate list diff is empty, or a lode entry explains the exception | P1-4 |
| No known hook bypass | Every bypass fixture exits 2 | P2-1 |
| Both harnesses deny the same actions | `permission-parity.sh` reports no gap | P2-2 |
| A removed rule ID cannot be reused | Seeded `E128160` fails the release gate | P2-4 |
| Release category and severity match source | Metadata gate passes | P2-5 |
| Cross-rule regressions are visible | Shared-helper mutation produces a snapshot diff | P3-1 |
| No analyzer throws or runs non-deterministically | Corpus run twice, zero exceptions, identical output | P3-2 |
| Every fixer has a decline test | Reflection test passes, allowlist reviewed | P3-3 |
| A fix cannot introduce another E128 rule | Canonical accept case fails on a seeded cross-rule diagnostic | P3-5 |
| Shared helpers have one home | Ban test passes, no allowlist entries | P4-1 |
| Analyzer structure is checked | Seeded misplaced analyzer and missing `Initialize` call fail | P4-2 |
| Instruction tier has no duplicate rule | Duplicate-phrase scan returns zero | P5-1 |
| Judgment rules have evals | Six-case harness with a recorded baseline | P6-3 |

## Phases

| Phase | Theme | Task IDs | Depends on | Effort |
| --- | --- | --- | --- | --- |
| 0 | Baseline and spike | P0-1 to P0-5 | None | S |
| 1 | Make failure loud | P1-1 to P1-4 | Phase 0 | S/M |
| 2 | Close escape hatches | P2-1 to P2-4 | Phase 0 | M |
| 3 | Behavior net | P3-1 to P3-5 | Phase 1 | M |
| 4 | Structural invariants | P4-1 to P4-4 | Phase 3 | M |
| 5 | Instruction and tooling debt | P5-1 to P5-4 | Phase 0 | M |
| 6 | Depth | P6-1 to P6-4 | Phase 3 | L |

Phase 1 and Phase 2 touch different files and can run in parallel. Phase 3
must precede Phase 4, because the consolidation in P4-1 relies on the corpus
diff from P3-1. Phase 5 is independent after the Phase 0 inventory. Phase 6
starts only after the corpus and property tests are stable.

```mermaid
flowchart TD
    P0["Phase 0: baseline and spike"]
    P1["Phase 1: make failure loud"]
    P2["Phase 2: close escape hatches"]
    P3["Phase 3: behavior net"]
    P4["Phase 4: structural invariants"]
    P5["Phase 5: instruction and tooling debt"]
    P6["Phase 6: depth"]

    P0 --> P1
    P0 --> P2
    P1 --> P3
    P2 --> P3
    P3 --> P4
    P0 --> P5
    P3 --> P6
    P5 --> P6
```

## Phase Detail

### Phase 0: Baseline and Spike

Measure before changing behavior. The warning spike decides whether P1-1 is a
one-line change or a ratchet. The hook spike decides whether the guard stays in
Bash or becomes a file-based app.

Output: `.claude/tmp/agent-hardening/baseline.md`, which records each number
and the command that produced it.

### Phase 1: Make Failure Loud

P1-1 adds `CodeFixTestRunner.StrictWarnings` and applies it to the fixers that
synthesize code. A global `Warnings` setting fails 355 of 1,233 tests, because
it also validates intentional input warnings. P1-2 ratchets the remaining
classes as their fixtures become warning-clean. P1-3 adds the `pull_request`
trigger to the `ci` job. P1-4 moves the local-only gates into CI. Never suppress
a warning to make a fixture pass. Fix the snippet, or record a per-test opt-out
with a reason.

### Phase 2: Close Escape Hatches

P2-1a hardens the command and git guards and tests every bypass. P2-1b covers
the remaining seven hooks. P2-2 aligns the two permission tiers and adds a
parity check. P2-4 makes the release check stateful and retires removed IDs.
P2-5 compares category and severity with the release rows. P2-3 deletes the
dead `pre-tool-use-guard`, because a hard block has no approval path.

### Phase 3: Behavior Net

P3-1 adds a committed corpus with a diagnostic snapshot. P3-2 runs the corpus
twice and asserts no exception and identical output. P3-3 requires a decline
test per fixer. P3-4 packs the analyzer and fails a consumer build on a known
violation. P3-5 runs every E128 analyzer over the fixed output of one accept
case per fixer. A fix that clears one rule and trips another now fails.

### Phase 4: Structural Invariants

P4-1 consolidates the duplicated helpers and bans local copies. P4-2 checks
analyzer placement and the `Initialize` contract. P4-3 checks fixer to analyzer
linkage. P4-4 moves the union ID constants into a shared linked source file, so
the literal disappears without a band violation.

### Phase 5: Instruction and Tooling Debt

P5-1 removes duplicate rules from the always-loaded tier. P5-2 makes `/yeet`
call `verify-and-ship.sh`. P5-3 adds the model fallback preflight. P5-4 starts
the port of `tdd-track.sh` and `coverage-areas.sh` to `tools/`. P5-4 may split
into its own plan if the first port grows beyond one phase.

### Phase 6: Depth

P6-1 adds CsCheck property tests for paths, semver, and the comment scanner.
P6-2 adds a sampled Stryker run for one analyzer family on a schedule, never on
a pull request. P6-3 adds the six-case judgment eval harness. P6-4 adds a
branch-coverage floor, set from a measured baseline rather than a guess.

## Approval Gates

These steps need explicit approval before they run. The plan lists them so no
agent starts them by default.

- Editing `.claude/settings.json` for P2-2.
- Deleting the four no-op fixers in the backlog item B-4.
- Deleting `scripts/violation-scan.sh` in B-8.
- Renaming public analyzer types in B-5. The names ship in the package.
- Adding any analyzer suppression. This plan adds none.

## Risks and Mitigations

| Risk | Mitigation |
| --- | --- |
| `CompilerDiagnostics.Warnings` breaks many fixer tests | Phase 0 spike counts them. Use a reviewed per-test opt-out list, never a global downgrade. |
| Pull request CI raises cost and queue time | Run the `ci` job only. Skip `analyzer-package-test.sh` on pull requests. |
| Hook hardening blocks valid commands | Build a false-positive fixture table first. Provide one documented override path that needs user intent. |
| Corpus snapshot churns on every rule change | One update command, reviewed like a test change. Keep the corpus small and stable. |
| Helper consolidation changes analyzer behavior | Do it after P3-1. Each move is behavior-preserving and must leave the snapshot unchanged. |
| Release-check rewrite breaks the shipping path | Keep the script as a shim. Run `analyzer-release-check-test.sh` after every change. |
| Porting two large scripts stalls the plan | P5-4 is time-boxed. If the classifier port exceeds the phase, stop and write a separate plan. |

## Rollback

Each phase lands as one branch and one squashed commit. Revert the commit to
restore the prior gate. P1-1 and P2-4 change gate strictness, so revert them
together with any fixture cleanup that depended on them.

## Related

- [Agent Hardening Context](agent-hardening-context.md): evidence, decisions, and rejected alternatives.
- [Agent Hardening Tasks](agent-hardening-tasks.md): the checklist.
- [Roadmap](../roadmap.md): the entry that points here.
- [Code Fix Failure Modes](../../lode/dotnet/analyzers/code-fix-failure-modes.md): the defect classes this plan targets.
- [Tooling Home](../../lode/infrastructure/tooling-home.md): the rule for P5-4.
- [Instruction File Maintenance](../../lode/infrastructure/instruction-file-maintenance.md): the rule for P5-1.
