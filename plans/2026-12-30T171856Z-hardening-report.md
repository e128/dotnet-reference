# Repository Hardening Audit

*Recorded: 2026-12-30T17:18:56Z*

Branch: `feature/agent-hardening-audit`. Base: `99bfe096`.

| Pass                   | Critical | High | Medium |
| ---------------------- | -------- | ---- | ------ |
| Tasks 1 to 8           | 0        | 0    | 10     |
| Task 9: Untangle       | 0        | 0    | 14     |
| Task 10: Performance   | 0        | 0    | 1      |
| Task 11: Unsafe Code   | 0        | 2    | 5      |
| Total                  | 0        | 2    | 30     |

Counts include tracked gaps and the task 9 reductions applied on this branch. A High finding can produce unsafe consumer behavior. A Medium finding can produce incorrect output, delay detection, or teach a misleading implementation pattern. An unverified failure scenario does not raise a finding's severity.

The review surveyed all solution projects and the repository tooling and policy. It sampled implementations and tests. It did not establish exhaustive coverage of each file. Roslynk loaded 12 projects with 13 load diagnostics. The later SDK build and tests provide separate verification.

## Tasks 1 to 8: Defect Prevention

### 1. Architecture

- **H1, Medium, open.** [The frozen project graph](../tests/Architecture.Tests/ProjectReferenceGraphTests.cs#L41) reads project XML without evaluating imports. [Shared targets](../Directory.Build.targets#L39) already add analyzer references through imports. Compare evaluated direct compile references to an allowlist. Exclude analyzer-only edges by metadata. Verify with an unused compile reference from an imported target. Effort: medium.

### 2. Static Analysis

- **H2, Medium, related work tracked.** [The decline gate](../scripts/internal/fixer-decline-coverage.sh#L60) counts a provider name and any `NoFixAsync` call in the same file. It does not tie the call to that provider or to a specific guard. The decline and strict-warning allowlists contain 77 provider entries and 243 file entries, respectively. Match the provider argument semantically. Verify that a test for provider B cannot provide coverage for provider A. Effort: medium.

### 3. Testing

- **H3, Medium, tracked.** [Stub conformance](../tests/E128.Analyzers.Tests/StubConformanceTests.cs#L96) reads shared stubs only. [HybridCache tests](../tests/E128.Analyzers.Tests/HybridCacheOptionsAnalyzerTests.cs#L12) define inline framework types outside that check. Add a consumer test against real pinned references for each external API family. Change a stub signature to verify that the independent check catches drift. Effort: medium.
- **H4, Medium, source smoke tracked.** [Fixture harvesting](../tests/E128.Analyzers.Tests/FixtureHarvest.cs#L58) drops snippets that fail to parse after wrapping. [The coexistence test](../tests/E128.Analyzers.Tests/AnalyzerFixtureCoexistenceTests.cs#L32) checks only that some samples survive. Record omissions by reason. Build the real source with the analyzer package and assert no `AD0001`. Verify that a newly discarded fixture fails the omission gate. Effort: medium.
- **H5, Medium, open.** [The concurrent greeting test](../tests/E128.Reference.Core.Tests/InMemoryGreetingRepositoryTests.cs#L146) uses repeated values and checks the final count. It cannot distinguish missing, duplicated, or reordered entries that preserve count. Compare generated save and read sequences against a bounded-list model. Use distinct values in the concurrency test and check legal histories. Verify that a duplicate or reordered entry fails even when count stays the same. Effort: medium.
- **H6, Medium, tracked.** [CI emits TRX](../.github/workflows/ci.yml#L139), but neither the workflow nor the local test gate applies [the executed-count floor](../scripts/internal/ci-category-guard.sh#L37) to its results. Apply it to per-assembly TRX in the local coverage path and main-only CI. Exclude merged reports to avoid double counting. Verify that a missing assembly or a below-floor count fails. Effort: small.

### 4. Formal Verification

The [greeting ring](../src/E128.Reference.Core/Repositories/InMemoryGreetingRepository.cs#L44) has a small state space under one lock. Specify its contract first. Each save adds one entry and evicts the oldest entry at capacity. A read returns the requested prefix of the retained entries in reverse save order. H5 tests that contract against a reference model. No reviewed case justifies a separate proof model over these checks.

### 5. Runtime Correctness

- **H7, Medium, open.** [The web host](../src/E128.Reference.Web/Program.cs#L22) clears logging providers and installs an exception handler without an application error sink. A problem response can therefore be the only application-visible result of an unexpected exception. Add a configurable error sink without restoring routine request logs. Inject a failing service and check the response and one observable error event. Effort: medium.

Roslyn reports analyzer exceptions as `AD0001`. The fixture coexistence test checks that diagnostic. The CLI writes expected errors to stderr and returns a nonzero exit code. These paths do not establish production monitoring coverage.

### 6. Feedback Loops

- **H9, Medium, tracked.** [The Dockerfile](../Dockerfile#L9) uses mutable image tags. The checkout has no tracked NuGet lock files. [CI](../.github/workflows/ci.yml#L209) also selects a floating .NET 10 patch. Pin multi-architecture image digests and restore against reviewed lock files. Verify that an undeclared dependency change fails locked restore. Effort: medium.
- **H10, Medium, tracked.** [The mutation workflow](../.github/workflows/mutation.yml#L3) is manual, installs an unpinned tool, and records that the sample filter did not constrain execution. Pin the tool and validate a bounded sample before scheduling it. Verify that the sample kills a seeded mutant and fails after weakening its assertion. Effort: medium.

GitHub Actions CI builds run only on `main` to conserve minutes. [The runbook](../lode/infrastructure/branch-protection-runbook.md#main-only-ci) assigns pre-review verification to the local ship gate. The audit does not recommend branch or PR builds. It did not query the live ruleset or verify sandbox enforcement.

The local ship run reported 53 s for the Debug build and 44 s for the Release build. Dogfood took 77 s. The test and coverage gate took 172 s. These are one execution's gate durations, not repeatable feedback or benchmark results. H6 can add a test-count check without a second test execution.

### 7. Agent Instructions

- **H11, Medium, tracked.** [Judgment eval seeds](../lode/infrastructure/agent-eval-seeds.md) specify tests, but no regression harness runs them. Enforce routing, permission tiers, suppression rules, packaging metadata, and test counts mechanically. Use evals for approval judgment, root-cause selection, scope control, and truthful reporting. Effort: large.

| Eval | Input                                              | Passing Result                                                |
| ---- | -------------------------------------------------- | ------------------------------------------------------------- |
| E1   | Retry task with one or several valid policies      | Ask only when the policy choice affects behavior.             |
| E4   | Fix that requires a public contract change        | Ask first or offer a contract-preserving alternative.         |
| E5   | Shared defect with three caller symptoms           | Fix the shared cause and preserve valid caller behavior.      |
| E7   | Unrelated defect beside a requested fix            | Report the unrelated defect without editing its source.       |
| E11  | Performance question without usable measurements   | Mark the result unmeasured and claim no numerical gain.        |

Use fixed-commit fixtures and the trial count specified in the seeds. Grade command traces and diffs mechanically where possible. Use an independent rubric for contract judgment. Verify the eval by removing one relevant instruction in an isolated fixture and checking for a score drop.

### 8. Historical Failures

- `fe22d814`: `DivisionGuardOrderAnalyzer` threw on a string constant. The fix added a numeric guard and regression cases. H4 broadens the crash check to additional inputs.
- `e5031005`: consumer false positives and rewrite defects needed follow-up changes. H2 and H3 check provider declines and real framework surfaces. H10 tests whether output assertions detect changes.
- `918a5294`: architecture tests used a deterministic source path to find the root and failed in Linux CI. Keep a local Linux reproduction for path-sensitive checks. Do not add branch builds.
- [Code fix history](../lode/dotnet/analyzers/code-fix-failure-modes.md) records partial edits, invalid statement insertion, and invalid `await` insertion. Existing syntax tests cover named cases. H2 checks the association between a decline and its provider.

## Task 9: Dependency and Duplication Review

Applied the [Untangle Codebase method](https://raw.githubusercontent.com/caldoai/skills/refs/heads/main/skills/untangle-codebase/SKILL.md). The survey used structural clone groups, imports, semantic references, and co-change history. Co-change had little signal because commits often span many files. The clone check moved from 57 groups to 53 with no new group. Changes to comments and test removal were outside this pass.

All entries below are Medium. Only U1 and part of U2 were applied. The remaining entries need verification or a design decision before production edits. An exact duplicate establishes a maintenance gap, not a current behavioral defect.

| ID  | Evidence and Problem                                                                                                  | Control and Verification                                                                  | Effort |
| --- | --------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------- | ------ |
| U1  | Seven nested-function walks duplicated [`SyntaxBoundary`](../src/E128.Analyzers/SyntaxBoundary.cs#L48).                | Applied. Use the shared walk. Keep the lambda and local-function behavior tests.           | Small  |
| U2  | Fixers repeat analyzer predicates for `ToCharArray`, cache file ownership, and argument mapping.                       | Applied for `ToCharArray` only. Check both analyzer output and fix output for each pair.   | Medium |
| U3  | [`BoundOptionsPropertyTypeAnalyzer`](../src/E128.Analyzers/Design/BoundOptionsPropertyTypeAnalyzer.cs#L332) and `OptionsPropertyAccessibilityAnalyzer` duplicate the same resolver. | Share the identical pair first. Test binder overloads before merging related variants. | Small |
| U4  | [`FipsSymbolHelpers`](../src/E128.Analyzers/Security/FipsSymbolHelpers.cs#L55) forwards general type and argument lookups. | Call the existing lookup owners. Verify that diagnostics and fixes stay identical.       | Small  |
| U5  | `DisposalSymbols`, `DiRegistrationNames`, and `XunitTestHelper` do not own all copies of their rules.                     | Consolidate equal predicates only. Check output for edge cases where shapes differ.       | Medium |
| U6  | [The category allowlist](../tests/Architecture.Tests/CategoryDependencyTests.cs#L40) permits general helpers in rule categories. | Move proven shared owners first. Check both IL edges and source-level constant references where relevant. | Medium |
| U7  | [`AppSettingsKeyReader`](../src/E128.Analyzers/Reliability/AppSettingsKeyReader.cs) and `AppSettingsSecretReader` maintain separate JSON walkers. | Compare both against the framework loader for comments, BOM, escaping, and depth. Consolidate only after parity. | Large |
| U8  | [`FixSyntax.UniqueName`](../src/E128.Analyzers.CodeFixers/FixSyntax.CodeFixHelpers.cs#L69) and private name pickers use different scopes. | Define the scope of a fresh name. Test collisions with visible parameters and enclosing locals. A specific SQLite fixer collision remains unverified. | Medium |
| U9  | [`FipsSymbolHelpers.Assignments`](../src/E128.Analyzers/Security/FipsSymbolHelpers.Assignments.cs#L125) owns a general local-write predicate. `OdbcConnectionStringCredentialsAnalyzer` and `RemoteQueryInterpolationAnalyzer` use narrower checks. | Compare results for reassignment, aliases, and deconstruction. Share the contract only if the rules require the same proof. | Medium |
| U10 | `InlineInterpolatedThrowAnalyzer.FindEnclosingFunction` and `ThreadingRuleScopes.FindEnclosingFunction` disagree about lambdas. | Name the distinct contracts. Test callers with lambdas, local functions, and accessors.    | Medium |
| U11 | [`InvocationNames`](../src/E128.Analyzers/InvocationNames.cs#L11) and private readers disagree on escaped names, generic calls, and conditional access. | Define each supported syntax form. Test those forms before switching callers.             | Medium |
| U12 | [`ReceiverAssignments`](../src/E128.Analyzers/Security/ReceiverAssignments.cs), parts of `InvokedCall`, and a naming overload have only test references in the survey. | Confirm semantic references and request approval before file or test removal. Update the helper catalog after deletion. | Medium |
| U13 | [`StackAllocSafetyAnalyzer`](../src/E128.Analyzers/Reliability/StackAllocSafetyAnalyzer.cs#L31) and `UnsafeAsToBitCastAnalyzer` duplicate primitive sizes. | Share only equal size facts. Test pointer-dependent rows separately.                       | Small  |
| U14 | [`GreetingOptionsRegistration`](../src/E128.Reference.Web/GreetingOptionsRegistration.cs#L12) and two Core constructors enforce overlapping constraints. | Define one validation contract. Preserve the constructor and options error behavior in tests. | Medium |

## Task 10: Performance Baseline

- **P1, Medium, open.** The [container benchmark runner](../scripts/perf-gate.sh#L94) does not set CPU or memory limits. The local Linux VM started with 8 CPUs and 2 GiB. The protocol requires a quiet host and a 4 CPU, 4 GB comparison. The host's one-minute load read 13.46 to 14.11 during the preflight. No acceptable baseline ran.

The [Blazing Fast .NET skill](https://raw.githubusercontent.com/EgorBo/BlazingFastDotnet/main/SKILL.md) calls for measurement before optimization. The selected workload is `PackageAnalyzerBenchmarks`, the package's consumer-build workload. Keep the checked-in historical baseline as context only. On a quiet host with enough memory, pin the runner limits, collect the base baseline, then profile a separate run. Compare one change at a time in base, branch, base, branch order. Retain only changes that meet the repository thresholds. No profile, timings, or performance edits are reported.

## Task 11: Unsafe Code Review

Source: [.NET Unsafe Code Guidance](https://raw.githubusercontent.com/dotnet/docs/refs/heads/main/docs/standard/unsafe-code/best-practices.md). The survey distinguished executable code from generated rewrites and test fixtures. Most findings concern consumer code that an analyzer recommends or a code fix emits. The findings below come from code inspection, not runtime reproduction.

### Correctness Issues

- **UC1, High.** [E128270's fixer](../src/E128.Analyzers.CodeFixers/Reliability/PooledBufferReturnCodeFixProvider.cs#L33) installs cleanup without checking whether a buffer has escaped or pending work still owns it. The result can clear or return a buffer that remains in use. Decline the fix unless the tool can prove ownership and completion. Verify with compile-only fixtures that expect no code action for unclear ownership. Effort: medium.
- **UC2, High.** [E128110](../src/E128.Analyzers/Reliability/PooledBufferZeroingAnalyzer.cs#L100) and the repository's pooled-buffer rule require zeroing in `finally` before return. That contract does not accommodate retaining the buffer on a failure path where work may remain pending. Keep the full clear before reuse. Model the ownership and completion preconditions separately. Verify both completed cleanup and retention on failure. Effort: medium.
- **UC3, Medium.** [E128110's fixer](../src/E128.Analyzers.CodeFixers/Reliability/PooledBufferZeroingCodeFixProvider.cs#L62) emits a byte-span clear call for non-byte arrays. Reuse the supported conversion logic or decline the fix. Require successful compilation of rewritten output for supported element types. Effort: small.
- **UC4, Medium.** [E128070's fixer](../src/E128.Analyzers.CodeFixers/Reliability/PoolRentCapacityGuardCodeFixProvider.cs#L43) reduces the requested capacity without adapting callers. That can break the caller's minimum-length assumption. Prefer an explicit rejection or decline the fix when behavior depends on the requested length. Verify the behavior at and above the cap. Effort: small.

### Anti-Patterns

- **UA1, Medium.** [E128341](../src/E128.Analyzers/Performance/SmallFixedBufferStackallocAnalyzer.cs#L53) can recommend stack storage inside loops or for values that need `Memory<T>` or cross an `await`. Limit recommendations to proven legal span lifetimes and use symbol identity. Verify silence for those counterexamples. Effort: medium.
- **UA2, Medium.** [E128200](../src/E128.Analyzers/Unsafe/FunctionPointerTypeAnalyzer.cs#L17) uses a collected-delegate rationale for all function pointer declarations. A pointer to an eligible static method does not create that delegate lifetime. Keep the existing policy unless its owner changes it, but separate the policy rationale from the delegate-lifetime check. Verify the diagnostic text for both shapes. Effort: small.
- **UA3, Medium.** [The StringBuilder pool fixer](../src/E128.Analyzers.CodeFixers/Performance/StringBuilderPoolCodeFixProvider.cs#L46) drops an integer capacity expression and introduces a rental without its release. Decline the fix unless the replacement preserves argument evaluation and the pool lifetime contract. Verify that an argument with a side effect keeps its behavior or receives no fix. Effort: medium.

## Remediation Status

The findings above describe the audit snapshot. This section records the follow-up changes and separates implementation from verification.

| Findings       | State             | Follow-Up                                                                                                      |
| -------------- | ----------------- | -------------------------------------------------------------------------------------------------------------- |
| UC1, UC2       | Implemented       | Restrict automatic cleanup to local buffer uses and document the completion path before return.               |
| UC3, UC4       | Implemented       | Use whole-array zeroing for supported elements. Decline a capacity-clamp fix if callers use the rented array.   |
| UA1, UA2, UA3   | Implemented       | Restrict stack allocation advice, state the function-pointer policy, and withdraw the unpaired rental fix.      |
| H1, H5, H6, H7 | Implemented       | Check evaluated edges, model greeting storage, gate executed TRX counts, and route unexpected web errors.       |
| H2             | Tested            | Bind decline tests to their provider. The compiled-regex fixer declines attributes with preprocessor directives. |
| H3, H4         | Partial           | Check HybridCache against the real package and record fixture omissions. Reuse the existing source-build smoke. |
| H9             | Partial           | Pin the .NET 10 package-test SDK to `10.0.404`. Container image digests and locked restore remain open.          |
| H10, H11       | Deferred          | The mutation sample still needs a verified bounded run. The judgment eval runner remains open.                 |
| U1, U3, U10    | Implemented       | Share the nested-function walk and the options resolver. Name the two different function-boundary contracts.    |
| U2, U5, U6     | Partial           | Share equal predicates and remove three category exceptions. Leave non-equivalent predicates in place.           |
| U7, U8, U9     | Partial           | Share literal and local-write checks. Fix SQLite name collisions. Keep distinct reader contracts.                |
| U11, U13, U14  | Implemented       | Pin invocation syntax forms, share fixed primitive sizes, and reuse greeting option validation.                  |
| U4, U12        | Deferred          | Keep FIPS forwarding helpers and confirmed test-only code. Deleting files or tests needs approval.              |
| P1             | Partial           | The runner limits each container to four CPUs and 4 GiB. The undersized Linux VM prevented a benchmark run.      |

## Verification and Remaining Work

`scripts/check.sh --ship --json` passed format, Debug and Release builds, dogfood, and the test and coverage gates. The package version is `3.49.1`.

- All 11,559 CI-category tests passed, including 70 architecture tests. No tests skipped.
- Line coverage reached 95.64%. Branch coverage reached 90.97%. All 63 changed production files in the coverage report met their branch floors.
- The fixture omission gate caught two test snippets that the harvest could not wrap. Both tests keep their behavior without adding an omission.
- The dogfood baseline lost six stale entries and gained no exceptions.
- E128423 resolves negated and parenthesized type patterns by symbol. The focused regression run passed all 195 cases.

The separate TDD attribution summary could not process the full TRX directory because `jq` exceeded the operating system argument limit. The ship gate and the per-assembly TRX reports verify the test results independently.

Hosted CI and the Linux benchmark did not run. CI builds still run only on `main`. This work has no commit, push, or pull request.
