# Hardening Audit Report

Generated: 2026-12-22T23:41:47Z
Branch: `refactor/agent-mistake-hardening-audit` (base `abf7769a`)
Scope: Critical, High, and Medium findings from the four requested operations. Nothing is committed or pushed.

## Repair Pass Status (2026-12-23T04:13:08Z)

The maintainer asked to fix all issues, then to ship. This section supersedes the per-finding status lines below, which record the audit snapshot. Agent claims were reviewed against the diff. The final gate result is the `/yeet` output, not this section.

Fixed in the tree:

- A1-1, A1-3, A1-4, A2-2, A2-3, A2-4: `LoopContext` and `NumericValue` own the loop and zero tests, `OperationUnwrapper` owns conversion walks, and architecture tests check the helper catalog, copied string tables, error severity, and fixer export attributes. `tools/clone-scan` runs as the `clone-scan` gate.
- A3-1, partial: the changed-file branch floor exists in `scripts/coverage-areas.sh` but is off by default. A coverage run measured 39 changed files below 85 percent (Security 90), and the maintainer chose to land it off. CI fetches full history and passes the push base, and the gate fails closed when it cannot resolve a merge base. The roadmap tracks the tests and the switch-on.
- A3-3, A3-4, A3-6, A3-7, A3-10, A3-11: downlevel consumer tests, a strict-warnings scan by content, multi-diagnostic Fix All tests, message-argument checks, tool self-tests in a gate, and no auto-written rule-count snapshot.
- A4-1: the lock is an atomic symlink, and a two-process test covers it.
- A6-1 local half: hooks and deny rules block pushes to `main`, `+refspec`, `--all`, `--mirror`, and `gh pr merge --admin`. The maintainer approved the `.claude/settings.json` and `opencode.json` changes.
- A6-3, A6-4, A6-5, A6-6, A6-7, A6-8: commit stamp checks, baseline growth and hook-fixture checks, deny-spelling normalization, build first, a code-only stamp, and an edit-time hook.
- A7-1 through A7-8, A8-2, A8-3, A8-8, A8-10: PR body validation, suppression gate, Lode gate, skill links, SystemPrompt prose gate, instruction contradictions, strict frontmatter, AOT test, all four Roslyn pins, fix replay, failure-class trailers, and wider documentation tests.
- Four analyzer defects found by the new tests: E128133 on .NET 8, E128229 owner type, E128281 filter metadata, and modifier trivia.

Changed by maintainer decision:

- A6-2 and A8-1: CI stays on `main` only. Every CI job carries a `main` guard. Renovate auto-merge is off, so a dependency PR needs a local check and a human merge.

Partial or open:

- A6-1 hosted half: the ruleset change is an external action. `lode/infrastructure/branch-protection-runbook.md` holds the payload. Confirm the live ruleset first.
- A1-5: PublicAPI files stay stale, and RS0016 and RS0017 stay off. Changing either needs approval.
- A3-2: stub conformance covers `TestStubs.cs` only, with 80 known drift entries.
- A3-5: decline allowlist reasons are not checked.
- A3-8: a stale dogfood row still passes.
- A3-9: mutation testing stays blocked.
- A3-12: the TRX test-count floor exists but CI does not run it.
- A3-13: three type-level rules have multi-part partial tests.
- A6-9: digest and tool pins need network lookups. The runbook lists them.
- A7-9, A8-9: the eval harness needs live model runs, which is a cost decision.
- A8-5, A8-6, A8-7, A8-11: ratchets block growth but do not force shrinkage. The crash net, consumer false positives, and assertion strength are only partly addressed.
- Ratchet markers: a `# ratchet-approved:` line added in the same change approves its own growth. Review shows it, but no tool proves a human wrote it. The 22 strict-warning entries are old debt that the wider scan found.
- E128062: `TestReferences.Net80Consumer` and `Net90Consumer` use a constructor form that the rule does not detect. The tests are valid, but the rule gap is open.
- Performance: no profile was taken. Runs were on a loaded machine before the later edits. `MultiStringEqualsOrChainAsync` still needs a quiet rerun. The branch claims no time gain.

## Executive Summary (Audit Snapshot)

The audit found 1 Critical, 16 High, and 39 Medium defects in the agent-mistake controls. The one Critical finding is that `main` has no effective protection. The branch fixed 3 findings in full and 6 in part. One finding did not reproduce. The rest stay open, and this report names the control for each.

The untangle pass removed duplicate helpers, and `scripts/build.sh` reports 0 warnings and 0 errors. The default CI test suite passed 10,251 of 10,251 before the last two additions. The new tests pass in their own classes.

Performance is neutral. Allocation moved by less than 1 percent on every benchmark. No time change cleared its noise threshold, and one analyzer benchmark needs a rerun on a quiet machine. The branch made no performance change.

The unsafe-code review found no unsafe code in shipped runtime code. It found one fixer defect, which this branch fixed, and six missing rules.

## Operations and Outcomes

1. **Hardening audit.** Five read-only agents covered the eight areas. Their evidence sits in the scratchpad reports named under Evidence.
2. **Untangle.** Five scoped passes (analyzers, fixers, reference app, tests, harness scripts) applied behavior-preserving consolidation. Details follow under Branch Changes.
3. **Performance.** Baseline measured against the base commit. No bottleneck exists in the changed code, so no optimization was attempted. See Performance Results.
4. **Unsafe-code review.** Findings split into correctness issues and anti-patterns. See Unsafe-Code Review.

## Findings by Severity

Status key: **Fixed** means the branch removed the cause. **Partial** means the branch fixed one part. **Open** means no change. **Not reproduced** means the claim failed on the base commit.

### Critical

- **A6-1, Open.** `main` has no effective branch protection. The only ruleset targets no branch, and the admin role bypasses it. Hook probes allowed `git push origin main`, `HEAD:main`, `+HEAD:main`, `--force-with-lease`, and `gh pr merge --admin`. Control: retarget the ruleset to the default branch with `non_fast_forward`, `pull_request`, and required checks. Add push-destination and `+refspec` blocks to `block-raw-git` and the deny list.

### High

- **A1-1, Partial.** Renamed helper copies evade the name ban. The branch added `OperationUnwrapper` with four named contracts, and the conversion-walk loop now appears in 9 files instead of 24. Six `IsInsideLoop` copies and four `IsZeroConstant` copies remain, each with its own contract. Control: fold them into `LoopContext` and a shared zero test, then add the clone gate from A2-3.
- **A2-1, Open.** Analyzer source skips its own rules before merge. Only the dogfood gate applies them, and it runs after merge to `main`.
- **A3-1, Open.** Coverage floors apply to totals only. A new rule with one `_Fires` test passes. Control: add a per-class branch floor for changed files.
- **A3-2, Open.** Hand-written framework stubs can drift from the real API, so a rule can pass its tests and never fire in a consumer.
- **A3-3, Open.** API-suggesting rules have no .NET 8 or .NET 9 consumer tests. Both runners default to Net100, and E128062 blocks older reference sets.
- **A3-4, Open.** The StrictWarnings gate lists only files named `*CodeFix*`, so fix tests elsewhere skip the warning check. The branch refactored the gate script but did not widen its file glob.
- **A4-1, Open.** Two scripts can reclaim an empty lock while its owner still initializes. The branch moved both into `acquire_dir_lock` in `scripts/lib.sh`, so one fix now covers both callers. The 0.2-second empty-lock retry is unchanged. Control: a deterministic two-process test, then an atomic lock or a documented bound.
- **A6-2, Open.** Hosted CI runs only after merge, since #316 removed the `pull_request` trigger.
- **A6-3, Open.** `commit.sh` skips its checks when a caller passes `--checked` or `--skip-precommit`. Nothing verifies the caller.
- **A6-4, Open.** Ratchet files and guard hooks can be loosened without review.
- **A7-1, Open.** No control checks PR bodies. The harness attribution reminder contradicts the repository rule against attribution.
- **A7-2, Open.** `[SuppressMessage]` in `src/` passes every gate. E128047 covers only `#pragma`.
- **A8-1, Open.** Renovate auto-merges and also bypasses the ruleset, while no pre-merge CI exists.
- **A8-2, Open.** The Roslyn band check covers two of four pins. The union pin and the `CodeStyle` pin escape it.
- **A8-3, Open.** No gate proves a regression test fails on the pre-fix source. Control: a fix-replay check that reads the `tdd-track.sh` ledger.
- **A8-4, Partial.** Statement-list edits in fixers have no gate. The branch added `FixSyntax.CanRemoveStatement` and `RemoveStatementAsync`, and made the low-value-test fixer keep `#if` directives balanced. No architecture test forbids a raw statement edit.

### Medium

Architecture and static analysis:

- **A1-2, Fixed.** `TypeHierarchy` duplicated `TypeSymbols.DerivesFrom`. The user approved deleting the empty class. `TypeSymbols` is the single owner.
- **A1-3, Partial.** The helper catalog missed 40 helper classes. The catalog gained rows for the new and consolidated helpers. No reflection test checks completeness.
- **A1-4, Partial.** Fixers copy analyzer rule tables. File-factory classification moved into `DisposalSymbols`. No gate detects a copied table.
- **A1-5, Open.** The PublicAPI baseline files are stale, and RS0016 and RS0017 are off.
- **A1-6, Partial.** The reference app showed two greeting paths with opposite error contracts. `Greeter` now owns formatting through an internal `Create`, and `GreetingService` calls it. The `/` route and the CLI composition were not changed.
- **A2-2, Open.** Ten non-FIPS rules default to error severity, and no gate checks the policy.
- **A2-3, Open.** No duplicate-code gate exists. Control: a `tools/clone-scan/` file-based app with a baseline that only shrinks.
- **A2-4, Open.** No test checks that every fixer carries `[ExportCodeFixProvider]` and `[Shared]`.

Testing:

- **A3-5, Open.** The decline allowlist grows, and its reasons are unchecked.
- **A3-6, Open.** Fix All runs with one diagnostic in most tests.
- **A3-7, Open.** Markup expectations skip diagnostic message arguments.
- **A3-8, Open.** The cross-rule regression net is small. A stale dogfood row prints a note and passes.
- **A3-9, Open.** Mutation testing stays blocked, so test strength has no measure.
- **A3-10, Open.** Tool self-tests and property tests run in no gate.
- **A3-11, Open.** Shipping auto-writes the rule-count snapshot, so the CI check cannot fail for a shipped change.
- **A3-12, Open.** No test-count floor exists, and retagging a test removes it from CI silently.
- **A3-13, Open.** No type-level analyzer test uses a multi-part partial type.

Runtime correctness:

- **A4-2, Not reproduced.** The audit claimed the pooled-buffer fixer emits invalid `ZeroMemory` for non-byte arrays. The base commit already zeroes `byte[]` directly, uses `MemoryMarshal.AsBytes` only for unmanaged element types, and declines the rest. The branch changed only the receiver check.
- **A5-1, Fixed.** The ring-buffer invariant `_next == Count % capacity` was false after the first overwrite. The remarks now state the true invariant.
- **A5-2, Fixed.** `SaveAsync` ignored a canceled token. It now calls `ThrowIfCancellationRequested` after the null check. A new test proves a pre-canceled token throws and stores nothing. The test was not run against the old code first.

Feedback loops and agent instructions:

- **A6-5, Open.** Deny rules match literal spellings only.
- **A6-6, Open.** `check.sh` runs about thirty text gates before the build and hides failure detail.
- **A6-7, Partial.** A Lode edit invalidates the whole check stamp. The branch centralized the stamp format in `lib.sh` but kept the whole-tree hash.
- **A6-8, Open.** No check runs at edit time.
- **A6-9, Open.** No content-hash restore lock exists, and the Dockerfile pins no digest.
- **A7-3, Open.** No gate runs `lode-check.sh`.
- **A7-4, Open.** The `violation-sweep` skill points at the deleted `scripts/violation-scan.sh`.
- **A7-5, Open.** The prose gate skips `prompts/SystemPrompt.txt`, the largest always-loaded file.
- **A7-6, Open.** Four contradictions sit in the instruction tier.
- **A7-7, Open.** Frontmatter rules warn and never fail.
- **A7-8, Open.** No test asserts `IsAotCompatible` on shipped apps.
- **A7-9, Open.** The judgment eval harness does not exist.

Historical failures:

- **A8-5, Open.** Fixer ratchet allowlists grow and never shrink.
- **A8-6, Open.** The analyzer crash net covers 4 corpus files.
- **A8-7, Open.** False positives surface in consumers after release.
- **A8-8, Open.** Repeat detection keys on free text. Control: a `Failure-Class:` commit trailer.
- **A8-9, Open.** The eval-harness blocker note is stale, since subagents run in this harness.
- **A8-10, Open.** Lode claims drift, and `DocumentationTests` reads only `docs/`.
- **A8-11, Open.** The coverage floor rewards execution, not assertion.

Counts: 1 Critical, 16 High, 39 Medium. Fixed 3 (A1-2, A5-1, A5-2). Partial 6 (A1-1, A1-3, A1-4, A1-6, A6-7, A8-4). Not reproduced 1 (A4-2). Open 46.

## Unsafe-Code Review

Source: Microsoft unsafe code best practices (26 sections). Scope: `src/`, `tools/`, `benchmarks/`.

**Result.** Shipped runtime code has no `unsafe` block, `fixed`, `stackalloc`, `Unsafe.*`, `NativeMemory`, `GCHandle`, P/Invoke, or `ArrayPool` rental. The repository sets no `AllowUnsafeBlocks`. It ships 24 unsafe-category analyzer files and fixers that emit unsafe-adjacent code.

### Correctness Issues

- **U-1, Medium, Fixed.** `StackAllocSafetyCodeFixProvider` converted `int* p = stackalloc int[n]` to `Span<int>` even when code indexed `p` with a `uint` or `long`. A pointer accepts those index types and `Span<T>` does not, so the fix produced code that does not compile. The new test `NoFix_WhenAnElementIsIndexedWithAnUnsignedValue` failed before the change and passes after. The fixer now requires every index to convert implicitly to `int`. The 4 fix tests and 24 guard-branch tests pass.
- Checked and sound: the `GetValueRefOrAddDefault` use in `tools/package-align/AlignmentFinder.cs` uses its ref before any dictionary change. The three `CollectionsMarshal.AsSpan` loops do not mutate their lists.

### Anti-Patterns and Rule Gaps

No existing rule covers these sections. All are Low severity, so they stay outside the tally.

- Section 4: negative constant offsets in `Unsafe.Add`.
- Section 7: `GC.KeepAlive` and `this` lifetime beyond function-pointer delegates.
- Section 8: cross-thread access to locals that hold references.
- Section 10: manual memory-access coalescing.
- Section 19: `[SkipLocalsInit]` (only `Unsafe.SkipInit` has a rule).
- Section 24: `Vector128.LoadUnsafe` and `StoreUnsafe` without bounds checks.
- Section 25: no fuzz harness exists.
- Section 20 tension: the Microsoft guide warns against `Return` in `finally` unless the buffer is finished. `security.md` and E128110 require zeroing in `finally`. The E128110 message already carries the caveat. Keep the repository rule.

## Branch Changes

Analyzers and fixers:

- Added `OperationUnwrapper`, `ArgumentLookup`, `SymbolAttributes`, `MetadataTypes.HasMethod`, and `InvokedCall.GetNameLocation`.
- Added nested-function traversal to `SyntaxBoundary`. Consolidated type queries, disposal sets, and enum normalization.
- Moved shared fixer logic into partial `FixSyntax`: statement removal, receiver checks, unique names, cap formatting, and await guards.
- Renamed `TaskTypes.IsTask` to `IsTaskOrTaskOfT`, because `TaskSymbols.IsTask` has a different contract.
- Deleted the empty `TypeHierarchy` class with user approval.
- Fixed `LowValueTestCodeFixProvider` to keep `#if` directives balanced. Added a test.
- Fixed the stackalloc fixer index check (U-1).

Reference app: `Greeter` owns greeting formatting, the ring-buffer remarks are correct, and `SaveAsync` honors cancellation. Public signatures are unchanged.

Test infrastructure: added `RepositoryRoot`, `HostReferences`, and `FixtureHarvest`. Centralized runner defaults in `CompilationSettings` and `TestReferences`. No existing test was deleted or weakened.

Shell: added `acquire_dir_lock`, `release_dir_lock`, `default_base_ref`, `merge_base_or_head`, check-stamp helpers, `json_lines_array`, and `read_allowlist` to `scripts/lib.sh`. The prose gate owns its 530-line budget.

Lode: updated `shared-helpers.md`, `code-fix-patterns.md`, `code-fixers-helpers.md`, `code-fixers-other.md`, `pooled-buffer-rules.md`, `testing.md`, and `shell-authoring.md`. The `testing.md` update also corrects a claim that `e128_minimum_framework_version` sets the default reference assemblies.

## Performance Results

**Method.** Base commit `abf7769a` in a throwaway worktree against the branch. Both built in Release inside the `mcr.microsoft.com/dotnet/sdk:11.0-resolute` Linux container. The container ran pinned to 4 CPUs and 1792 MiB. Runs alternated base, branch, base, branch with the `--gate` short job. Raw BenchmarkDotNet JSON sits in `artifacts/bench/results/` and in the base worktree.

**Machine load.** The one-minute load average read 3.9 to 5.3 at run start. This is not a quiet machine, and the host shared CPU with the container VM. Treat every time figure as indicative.

Control rows: the four Core benchmarks cover code the branch changed (`Greeter`, `GreetingService`, repository) and so are not controls. No untouched control suite ran.

| Benchmark                     | Original (time, alloc)  | Current (time, alloc)   | Time %            | Alloc % |
| ----------------------------- | ----------------------- | ----------------------- | ----------------- | ------- |
| Core GreetDefault             | 3.03 ns, 0 B            | 2.71 ns, 0 B            | noise             | 0       |
| Core GreetNamed               | 49.6 ns, 0 B            | 59.0 ns, 0 B            | noise             | 0       |
| Core GreetAndSaveAsync        | 147.5 ns, 0 B           | 158.4 ns, 0 B           | noise             | 0       |
| Core GetRecentTenAsync        | 189.1 ns, 0 B           | 122.8 ns, 0 B           | noise             | 0       |
| Web GetRootAsync              | 79.2 us, 13,028 B       | 59.6 us, 12,992 B       | -24.7, noise      | -0.27   |
| Web GetGreetingsAsync         | 88.3 us, 17,042 B       | 92.4 us, 17,113 B       | +4.6, noise       | +0.42   |
| Web PostGreetingAsync         | 121.2 us, 17,840 B      | 119.4 us, 17,956 B      | -1.5, noise       | +0.65   |
| Analyzer AllThreeAsync        | 3.388 ms, 360,977 B     | 3.436 ms, 361,070 B     | +1.4, noise       | +0.03   |
| Analyzer ExcessiveInheritance | 0.953 ms, 95,428 B      | 0.891 ms, 95,732 B      | -6.5, noise       | +0.32   |
| Analyzer InsecureRandom       | 3.059 ms, 349,848 B     | 2.972 ms, 349,977 B     | -2.8, noise       | +0.04   |
| Analyzer MultiStringEquals    | 0.730 ms, 102,284 B     | 0.844 ms, 102,432 B     | +15.5, unresolved | +0.14   |
| Package AllPackageAnalyzers   | 19.145 ms, 4,345,710 B  | 18.609 ms, 4,318,649 B  | -2.8, noise       | -0.62   |

Current is the mean of the two branch runs. Original is the mean of the two base runs.

- **Allocation.** Every change is under 1 percent, so none counts under the 1 percent threshold. Core benchmarks allocate 0 B on both sides.
- **Time.** Base runs differ from each other by up to 20 percent (`GetRootAsync`: 87.9 us, then 70.4 us). That noise exceeds every measured branch difference except `MultiStringEquals`. No row clears the larger of 2 times noise and 3 percent, so every time row is neutral. The report claims no time gain.
- **Unresolved row.** `MultiStringEqualsOrChainAsync` ran 925.9 us on branch run 1 and 761.2 us on run 2, against 733.9 and 726.5 us on the base. Run 2 is +4.8 percent with 4.4 percent error. A small regression cannot be excluded. Rerun on a quiet machine before the branch ships.
- **Profiling.** No profile was taken. The measurements show no hot-path regression to explain, and the branch changed no algorithm. The largest per-operation cost is the analyzer package run (about 19 ms and 4.3 MB), and no change targets it.
- **Not run.** The smoke check before the final "after" run. A Linux container run with 4 GB. A startup or first-iteration comparison.
- **Cleanup.** The base worktree sits at `.claude/tmp/perf-base`, and the Podman volume `e128-perf-nuget` holds the NuGet cache. Both are mine and remain until you remove them.

## Verification State

- `scripts/build.sh --errors`: 0 warnings, 0 errors, run after the stackalloc fixer change.
- `scripts/test.sh` default CI suite: 10,251 passed, 0 failed. This ran before the `SaveAsync` and stackalloc changes.
- Podman category: 2 of 2 passed after the image was prebuilt.
- After the last edits: `InMemoryGreetingRepositoryTests` 16 of 16, `StackAllocSafetyCodeFixTests` 4 of 4, `StackAllocSafetyGuardBranchTests` 24 of 24.
- Shell: `lint-shell.sh` 118 scripts with 0 findings. Five shell fixture suites passed.
- `scripts/format.sh --changed` after the last edit: no C# file changed.
- `scripts/check.sh` after the last edit: every gate passed (format, build, release build, rule count, release metadata, and the default test suite) except `analyzer-release`. That gate fails because analyzer sources changed while `<Version>` still equals the base (3.40.1). The fix is `scripts/internal/version-bump.sh E128.Analyzers --base abf7769a`. This audit did not run it, because a version bump belongs to the ship step.
- Not run: `scripts/test.sh --all` (the full category set) after all fixes.
- Roslynk reports false errors on `union` syntax and on missing restored references. Treat `scripts/build.sh` as the compile authority.

## Review Guide

1. A6-1 first. It needs a repository setting change, which this audit did not make.
2. Read `OperationUnwrapper` and the four contracts before approving more consolidation.
3. Confirm the deletion of `src/E128.Analyzers/TypeHierarchy.cs`. It is an unstaged deletion.
4. The `SaveAsync` change alters observable behavior for a canceled request. It follows the `GetRecentAsync` contract.
5. Rerun the `MultiStringEqualsOrChainAsync` benchmark on a quiet machine.

## Rollback

Nothing is committed, so the base branch is untouched. Run `git diff` to review the working tree. To discard the work, abandon the branch. Remove `.claude/tmp/perf-base` with `git worktree remove`.

## Evidence

Files in the session scratchpad (outside the repository): `findings-1-2.md`, `findings-3.md`, `findings-4-5.md`, `findings-6-7.md`, `findings-8.md`, `findings-unsafe.md`, and `untangle-1-analyzers.md` through `untangle-5-harness.md`. External guidance: the untangle skill, the BlazingFastDotnet skill, and Microsoft's unsafe code best practices. The scratchpad can be cleared by a reboot. Copy any file you need to keep.
