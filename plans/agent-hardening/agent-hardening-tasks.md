# Agent Hardening Tasks
*Updated: 2026-12-09T12:43:47Z*

Checklist for [agent-hardening-plan.md](agent-hardening-plan.md). Each task is
one commit-sized change. Run the verification before you mark a task complete.

## Phase 0: Baseline and Spike

- [x] P0-1 Record the baseline numbers in `.claude/tmp/agent-hardening/baseline.md`
  - Capture the fixer test count, the `NoFix` file count, the `BranchCoverage` file count, and the test count.
  - Verify: every number names the command that produced it.

- [x] P0-2 Spike `CompilerDiagnostics.Warnings` in `CodeFixTestRunner` and count the failures
  - Do not commit the spike. Record the failing test list and the warning IDs.
  - Verify: the count decides whether P1-1 needs a per-test opt-out ratchet.
  - Result: 355 of 1,233 fail. The cause is input-snippet warnings. P1-1 uses an opt-in ratchet.

- [x] P0-3 Measure guard hook latency and bypasses
  - Time `block-raw-commits` and `block-raw-git` over 50 runs on an idle machine.
  - Record the p95 and the bypass list from the audit.
  - Verify: the p95 decides whether P2-1 stays in Bash.
  - Result: about 87 ms per call. All seven bypasses and malformed JSON exit 0.

- [x] P0-4 Inventory duplicate helper signatures in `src/E128.Analyzers`
  - List each `Implements`, `IsDisposable`, `IsTaskLike`, and `Unwrap` definition with its file and contract.
  - Verify: every duplicate is classified as identical, subset, or different.
  - Result: the P4-1 pass classified every duplicate by contract and removed it. The inventory lives in the P4-1 entries.

- [x] P0-5 Inventory the instruction tier and the catalog metadata
  - List each rule, its owning file, and whether a gate or an eval owns it.
  - Record the catalog description character count and the duplicate phrases.
  - Verify: P5-1 and P6-3 have a disposition for every rule.
  - Result: the `prose-gate.sh` duplicate scan and the baseline byte counts cover this. P5-1 found one real duplicate. P6-3 stays open for the eval harness.

## Phase 1: Make Failure Loud

- [x] P1-1 Add `StrictWarnings` and apply it to the high-risk fixers
  - Add `CodeFixTestRunner.StrictWarnings` in `tests/E128.Analyzers.Tests/CodeFixTestRunner.cs`.
  - Apply it to nine classes: chain verification, comparer set, decompression bound, HTTP body bound, certificate bypass, linear lookup, sort hoist, sync call, and the linear lookup branch suite.
  - Keep the four generator-dependent files on `CompilerDiagnostics.None`.
  - Verify: 75 tests pass with warnings enforced. `scripts/check.sh` passes.

- [x] P1-2 Ratchet the remaining fixer test classes to `StrictWarnings`
  - Fourteen classes pass with warnings enforced: `ChainVerificationFlags`, `ComparerSetCollection`, `DecompressionBound`, `HttpBodyBound`, `HttpClientCertificateBypass`, `LargeStructByValue`, `LinearLookupInLoop`, `LinearLookupInLoopBranchCoverage`, `SortHoist`, `SyncCallInAsyncContext`, `ThreadAssertionInAsyncMethod`, `UnionSwitchDiscardArm`, `SwallowedAssertion`, and `UnawaitedSwitchToMainThread`.
  - `SwallowedAssertionCodeFixTests` drops its xunit package reference for a source stub of `Xunit.Assert` and `Xunit.FactAttribute`. The analyzer resolves both by metadata name, so the stub works and no CS1701 arrives.
  - `UnawaitedSwitchToMainThreadCodeFixTests` disables CS0649, CS1591, and CS4014 with one `#pragma` line in the snippet. The unawaited call is the subject of the rule, and the pragma is fixture text, never a repository suppression.
  - Verify: each converted class passes and appears in `.claude/tmp/agent-hardening/baseline.md`. Fifteen tests moved in the last two classes.

- [x] P1-3 Run the `ci` job on `pull_request`
  - Edit `.github/workflows/ci.yml`. Skip `analyzer-package-test.sh` on a pull request.
  - Keep `contents: read` and the existing concurrency group.
  - Verify: open a pull request with a seeded failing test, expect a red check.

- [x] P1-4 Move the local-only gates into CI and `check.sh`
  - Add `comment-scan.sh`, `rule-count.sh --check`, `readme-table-diff.sh --analyzer`, and `coverage-areas.sh --self-test`.
  - Put the cheap text gates in the `lint` job. Put `rule-count` after the build.
  - Verify: delete one README row, expect a red check. `scripts/check.sh` passes locally.

## Phase 2: Close Escape Hatches

- [x] P2-1a Harden the command and git guards
  - Replace substring matching with a segment and argv check in `.claude/hooks/hook-segments.sh`.
  - Fail closed when `jq` or the payload is missing. Block raw `git commit`, `git status`, shell `-c`, command substitution, `xargs`, `find -delete`, flag-reordered `grep -r`, and raw `dotnet msbuild`.
  - Extend `scripts/hook-test.sh` with 42 cases, including every bypass and false positive.
  - Verify: each bypass exits 2, and each allowed command exits 0.

- [x] P2-1b Cover the remaining seven hooks with payload fixtures
  - Add cases for `init-session`, `user-prompt-submit`, `post-format-reread-reminder`, `stop-failure`, `stop-violations`, `validate-agent-frontmatter`, and `post-tool-use-memory-sync`.
  - Add a coverage loop that fails when a hook file has no case.
  - Run every side-effecting hook in a throwaway sandbox under `.claude/tmp/hook-test/`.
  - Result: 76 cases pass. The suite leaves no sandbox behind.
  - Verify: `scripts/hook-test.sh` drives every hook file.

- [x] P2-2 Make the two permission tiers agree
  - Add the missing deny entries to `opencode.json`: 17 shell patterns and 3 read paths.
  - Add `scripts/permission-parity.sh` and run it in `check.sh` and CI.
  - Verify: the parity script reports no missing or extra deny or ask rule.

- [x] P2-3 Delete `pre-tool-use-guard`
  - Delete the hook and its opencode plugin reference.
  - Keep the `ask` rule on `Edit(.claude/settings.json)` as the approval path.
  - Block a shell write to `.claude/settings.json` in `block-raw-commands`. A read is allowed.
  - Verify: `cat .claude/settings.json` exits 0, a write exits 2, and the Edit tool still asks.

- [x] P2-4 Retire removed rule IDs in the release gate
  - Parse New, Changed, and Removed sections separately in `scripts/internal/analyzer-release-check.sh`.
  - Fail on reuse of a removed ID and report the removed set in JSON.
  - Add the fixture case to `scripts/analyzer-release-check-test.sh`.
  - Verify: the fixture reuses `E128902`, and the gate fails with `"reused":["E128902"]`.

- [x] P2-5 Compare rule category and severity with the release row
  - Add `--release` to `tools/analyzer-rule-count`. It reads the base and union assemblies and prints per-ID category and severity.
  - Add `scripts/internal/analyzer-metadata-check.sh` with a `--self-test`, and run it after the build in `check.sh` and CI.
  - Correct the seven drifted release rows with Changed Rules entries in `Unshipped.md`.
  - Verify: the metadata gate passes. A seeded severity or category change fails it.

## Phase 3: Behavior Net

- [x] P3-1 Add a committed corpus and a diagnostic snapshot
  - Add `tests/Corpus/` with four files: loops, async, disposal, and security.
  - Add `CorpusDiagnosticsTests` to compile the corpus once and record `(file, line, column, rule)`.
  - Update with `UPDATE_CORPUS_SNAPSHOT=1`.
  - Result: 11 diagnostics across four files.
  - Verify: the snapshot passes unchanged.

- [x] P3-2 Assert no analyzer throws and the output is deterministic
  - Run every analyzer over the corpus twice in the same test assembly with concurrent analysis off.
  - Assert zero exceptions and identical sorted diagnostics.
  - Verification: `Corpus_IsDeterministicAndThrowsNothing` passes.

- [x] P3-3 Cover the decline branches that no test reaches
  - Gate built: `scripts/internal/fixer-decline-coverage.sh` fails on a provider with no test file that calls `NoFixAsync`. The gate matches a test file by its text, so a provider covered by an analyzer-named file counts as covered. Wired into `check.sh` and the CI `lint` job.
  - Current: 97 of 178 providers covered, 3 intentional no-op, 78 allowlisted in `scripts/internal/fixer-decline-allowlist.txt`.
  - Every allowlisted line carries one of two verified reasons: a defensive guard, where the analyzer reports only where the guard passes, or no decline branch, where the fixer offers an action for every report.
  - `ByteSizeForDataSize`, `TimeSpanForDuration`, `FileSystemPath`, `EnumIfElseChain`, `MutableStaticReadonlyArray`, `StaticNumericIncrement`, `DisposableSingletonFactory`, and `GeneratedRegexTimeout` now call `NoFixAsync`.
  - `MutableStaticReadonlyArrayCodeFixProvider` moves its array-type check in front of registration. It offered an action and returned the document unchanged for an aliased array type.
  - Reachable cases came from four shapes: a value default, a fixer that refuses a signature change, syntax the analyzer accepts but the rewrite cannot express, and a constructor shape the analyzer accepts but the fixer cannot rewrite.
  - Verify: `sd 'NoFixAsync' 'DeclineProbeAsync' tests/E128.Analyzers.Tests/SortHoistCodeFixTests.cs` turns the gate red with `"missing":["SortHoist"]`. Restoring the file turns it green.

- [x] P3-4 Add a packaged end-to-end rule fixture
  - Pack the real analyzer project into a temporary feed and compile a consumer that triggers E128003.
  - The consumer sets `TreatWarningsAsErrors=true`. The fixture asserts the build fails with `E128003`.
  - Verify: `analyzer-package-test.sh` reports 20/20.

- [x] P3-5 Run every E128 analyzer on each fixer's canonical accept case
  - `AllAnalyzers.Instances` holds the base and union analyzer set. The corpus test and the fixer runner share it.
  - `CodeFixTestOptions.ResidualDiagnosticIds` runs every analyzer over the source and over the fixed text, then fails on a rule only the fixed text reports. Matching is by rule ID.
  - `StrictWarnings` enables the check, so the nine high-risk fixer classes run it on every accept case. 75 tests pass.
  - Result: an absolute-zero check failed four classes on `E128286`, which the input snippet already tripped. The differential form passes all nine.
  - Verify: the spike run recorded the four false positives before the baseline comparison landed.

## Phase 4: Structural Invariants

- [x] P4-1a Consolidate the type helpers
  - Move the five `Implements`, four `IsTaskLike`, and four three-argument `IsDisposable` definitions into `TypeSymbols`, `TaskTypes`, and `DisposableTypes`.
  - Verify: the corpus snapshot is unchanged and 81 affected tests pass.

- [x] P4-1b Consolidate `Unwrap` and ban local copies
  - Classified the 26 `Unwrap` definitions by contract. Twelve collapsed into `ExpressionUnwrapper.Parentheses`, `ParenthesesAndCasts`, or the new `ParenthesesAndAwaits`.
  - The other fourteen carry a contract name: `UnwrapConversion`, `UnwrapImplicitConversion`, `UnwrapValueConversion`, `UnwrapNullForgiving`, `UnwrapCollectionSource`, `UnwrapJoinSource`, `UnwrapEndpointSource`, `UnwrapOperand`, `UnwrapComparisonOperand`, `UnwrapQuerySource`, `StripSpanAccess`, `StripParentheses`, and `EnclosingParentheses`.
  - `AnalyzerStructureTests.NoPrivateUnwrapHelper` fails on any private `Unwrap` under `src/`.
  - Result: the corpus snapshot is unchanged and 7,964 tests pass.
  - Verify: the ban test fails on the old names, and the full suite stays green.

- [x] P4-2 Check analyzer placement and the `Initialize` contract
  - Add `tests/Architecture.Tests/AnalyzerStructureTests.cs` against the six-assembly baseline.
  - Assert analyzers live only in the analyzer assemblies and fixers only in the fixer assembly.
  - Assert every analyzer calls `EnableConcurrentExecution` and `ConfigureGeneratedCodeAnalysis`.
  - Verify: delete one `Initialize` call, expect red. Move an analyzer to the fixer assembly, expect red.

- [x] P4-3 Check fixer to analyzer linkage
  - Assert every `E128` entry in `FixableDiagnosticIds` has a descriptor in the analyzer or union assembly.
  - Scope the check to `E128` IDs, because `NamingStyleCodeFixProvider` fixes `IDE1006`.
  - Verify: empty one provider's list, expect red. Point a fixer at `E128999`, expect red.

- [x] P4-4 Move the union ID constants into a shared registry
  - Add `src/E128.Analyzers.Union/UnionRuleIds.cs` and link it into the fixer project.
  - Update the union analyzers and the fixer. Keep the Roslyn 5.9 band intact.
  - Verify: `scripts/analyzer-package-test.sh` passes and the literal is gone.

## Phase 5: Instruction and Tooling Debt

- [x] P5-1 Remove duplicate rules from the always-loaded tier
  - `scripts/prose-gate.sh` now reports every eight-word run that repeats across two tier files, one line per run. A window that holds a file name is skipped, because a repeated pointer costs nothing.
  - The scan found one real copy: the source-comment rule lived in `AGENTS.md` and `.claude/rules/quality-gates.md`. `AGENTS.md` now points at the owner.
  - `prompts/SystemPrompt.txt` lost the automation detail that `AGENTS.md` and `tools/` own. It went from 278 lines to 270.
  - Result: `scripts/prose-gate.sh --json` reports `"duplicate_hits":0` and `"tier_hits":0`.
  - Verify: duplicate a tier sentence and the gate names the two files. Remove it and the gate returns to zero.

- [x] P5-2 Make `/yeet` call `verify-and-ship.sh`
  - The skill keeps the staleness guard, the release chores, the message, and the pull request body. It calls `scripts/verify-and-ship.sh --message` for the pipeline.
  - `verify-and-ship.sh` took a `--skip-tests` flag, so the fast path stays one call. It replaces `check.sh --all` with `format.sh --check`.
  - Result: the skill is 53 lines. `scripts/verify-and-ship-test.sh` reports 31 of 31 cases, one of them new for the flag.
  - Verify: `scripts/verify-and-ship-test.sh` passes and `wc -l` on the skill reports 53.

- [x] P5-3 Add the subagent model fallback preflight
  - `.claude/hooks/init-session` reads the session model and reports every agent definition that pins its own `model:`.
  - `.claude/hooks/validate-agent-frontmatter` warns on the same pin at commit time.
  - Result: 79 hook cases pass, two of them new. Model availability cannot be tested offline, so the pin is the detectable fault.
  - Verify: `scripts/hook-test.sh` covers the pin warning and the quiet tree.

- [x] P5-4 Port the TDD classifier and the coverage parser to `tools/`
  - The classifier lives in `tools/tdd-track/Program.cs`. The script calls it for `classify` and `analyze`, and `self-test` covers the seven branch outcomes and six failure-kind samples.
  - Result: the 63-line jq classifier is gone, and `scripts/tdd-track-test.sh` passes 6 of 6 cases with 105 assertions.
  - The coverage parser stays in Bash. It works, it carries a fixture suite, and P6-4 moved its gate logic without a rewrite. Port it only when a second consumer needs the same parse.
  - Verify: `scripts/tdd-track-test.sh` and `coverage-areas.sh --self-test` pass.

- [x] P5-5 Record the hardening audit prompt as an agent
  - Add `.claude/agents/hardening-auditor.md` with the eight areas, the finding shape, and the read-only boundary.
  - Point to it from the `AGENTS.md` Task References list.
  - Result: `scripts/internal/opencode-agents.sh sync` generates 17 agents with no difference.
  - Verify: the agent frontmatter validator accepts the definition, and `AGENTS.md` names the file.

## Phase 6: Depth

- [x] P6-1 Add CsCheck property tests for the pure helpers
  - Cover path containment, semver precedence, and the comment scanner.
  - `NameSuffixesPropertyTests` and `PathNamePatternsPropertyTests` cover suffix boundaries, the `xpath` exclusion, CLI name matching, and directory-wins classification.
  - `tools/comment-scan` ports the non-doc comment line rule, with a `self-test` and a `prop-test` mode. `scripts/comment-scan.sh` calls it for `count` and `list`.
  - `tools/semver-compare` ports semver precedence, with the same two modes. `scripts/internal/analyzer-release-check.sh` calls it, and its 38 fixture cases pass.
  - Verify: 10,000 generated cases pass, or a counterexample is fixed. The first semver property draft failed on a wrong assumption and was corrected: appending `-alpha` lowers a version only within the same core.

- [ ] P6-2 Add a sampled mutation run
  - Stryker 5.2.0 is installed. `src/E128.Analyzers/stryker-config.json` names the analyzer project, its test project, and `**/Sha256CreateObsoleteAnalyzer.cs` as the sample.
  - `.github/workflows/mutation.yml` installs the tool and runs the sample from the project directory. It has no schedule and no pull-request trigger.
  - Blocked: Stryker ignores the mutate filter in every tested form and creates 35,695 mutants for the whole project. The forms were a bare name, `**/name`, an absolute path, and the `mutate` config key with no config file present. The runner also needs the project directory as the working directory, because a solution file in the working directory forces solution context, which rejects explicit test projects.
  - Next: retry after a Stryker release that fixes the filter. Then record the baseline score and the score after one deleted test.
  - Rechecked 2026-12-09: the latest `dotnet-stryker` release is still 5.2.0, the installed version. No retry is possible.
  - Verify: the baseline score is recorded and a deleted test lowers it.

- [ ] P6-3 Add the judgment eval harness
  - Build `tools/agent-evals/` with six seeded tasks and five runs each.
  - Score: ambiguous decision, failing-test reporting, unrelated-change preservation, API-change approval, claim without evidence, root cause versus symptom.
  - Gate at 80 percent per case.
  - The `model_not_found` blocker is stale. On 2026-12-22 the hardening audit and its repair pass ran as unpinned subagents.
  - Waiting on a cost decision: twelve instruction cases and five history cases at five runs each need live model runs and a model grader. The seed cases and the contract live in `lode/infrastructure/agent-eval-seeds.md`.
  - Verify: a baseline is recorded, then a rule change moves it.

- [x] P6-4 Add a branch-coverage floor
  - `scripts/coverage-areas.sh` takes `--min-branch PCT`. The summary carries `branch_pct`, `branches_hit`, and `branches_total`. The self-test adds a fixture line with `condition-coverage="50% (1/2)"` and two cases.
  - Measured baseline: 85.99 percent, 25,461 of 29,608 conditions. The CI gate runs `--min-line 80 --min-branch 85 --min-assembly 80`, so the floor sits one point under the baseline.
  - Verify: `--min-branch 90` over the same reports exits 1 and names the shortfall. `--min-branch 85` exits 0. A single deleted branch test moves the total by less than the one-point cushion, so raise the floor to 85.9 once two Linux runs hold at or above 85.99.

## Backlog: Not Scheduled

These findings are real. They are outside the roadmap and start only after the
phases above.

- [ ] B-1 Replace the 316 descriptor literals with a typed factory
  - Deferred. B-2 compares every category in the compiled descriptors with its folder, and the metadata gate compares severity with the release rows. A factory would add IDE-time feedback only, at the cost of a 309-file diff.
  - Reopen only if a second invariant needs the factory, or if the literals drift again.
- [x] B-2 Freeze the folder to category map and validate the category allowlist
  - `AnalyzerStructureTests.EveryAnalyzerCategoryMatchesItsFolder` reads every descriptor in the base and union assemblies and compares its category with the namespace segment.
  - The map is the allowlist. An unknown folder, a new category, or a copy-pasted wrong category fails the gate.
  - Two exceptions are named in the map: `FileSystem` maps to `E128-Design`, and one `GeneratedRegexAnalyzer` descriptor reports in `E128-Security`.
  - Verify: changing `EmptyStringLiteralAnalyzer` to `E128-Design` fails with `category E128-Design, folder Style, allowed E128-Style`. Restoring it passes 6 of 6.
- [x] B-3 State the real rule for the no-op fixers
  - The false claim is gone. `ConstructorNewDiRegisteredCodeFixProvider` no longer says that every analyzer has a paired provider.
  - The real rule: the provider registers the diagnostic ID so the suppress-or-configure lightbulb appears, and it offers no action.
  - The three providers and their reasons are recorded in `lode/decisions/code-fixers-reliability.md`, section "No-op reliability fix providers".
  - Deleting them stays open. File deletion needs the user.
  - Verify: the three providers compile and `scripts/build.sh` reports no error.
- [x] B-4 Rename the seven analyzer types with the `E128` infix
  - Approved by the maintainer. `InCancellationTokenAnalyzer`, `InRefStructAnalyzer`, `InMutableStructAnalyzer`, `RedundantHashSetInFrozenSetAnalyzer`, `HardcodedTmpPathAnalyzer`, `GuidNewGuidTempPathAnalyzer`, and `NonXmlDocCommentAnalyzer` replace the infixed names.
  - The rename covers the type, the file, the tests, the fixer references, the package README, and the decision records.
  - `PublicAPI.Unshipped.txt` records a `*REMOVED*` row for each old name and a row for each new name, which matches the existing removal convention in that file.
  - `lode/dotnet/analyzers/authoring.md` now states the naming rule, so a new rule does not reintroduce the infix.
  - Verify: `scripts/build.sh` reports no error, and the 66 tests of the renamed classes pass.
- [x] B-5 Widen `comment-scan.sh` to trailing comments
  - `tools/comment-scan` now finds a comment start outside a string or character literal. A URL in a string and a verbatim escape stay allowed.
  - Five sites carried a trailing comment. Two became XML doc summaries on their constants, and three lost a comment that restated the code.
  - Verify: `self-test` and `prop-test` pass with the new cases. `scripts/comment-scan.sh` reports no non-doc comment in `src/`.
- [x] B-6 Freeze the package edges and centralize the analyzer directory list
  - `PackageReferenceTests.ProjectToPackageEdgesStayFrozen` holds 29 project-to-package edges. A new dependency needs an entry in the list.
  - `PackageReferenceTests.EveryCentralPinIsAnExactVersion` rejects a range or floating pin in `Directory.Packages.props`.
  - Central package management already rejects an unpinned reference, so the edge list is the part that needs a gate. Two further tests for that pairing were dropped as redundant with restore.
  - `scripts/internal/port-rule.sh` reads the analyzer directory tree instead of a hardcoded category list. A new category needs no script edit.
  - Verify: a seeded `CsCheck` reference on `Architecture.Tests` fails with `Architecture.Tests|CsCheck` at position 0. Restoring the file passes 2 of 2. `--category Bogus` exits 1, `--category ../../etc` exits 1, and `--category FileSystem` exits 0.
- [x] B-7a Add a file-length baseline
  - `FileLengthTests` ratchets each file under `src/` to 400 lines. Each file above that needs an entry that records its current length.
  - The entry is a hard upper bound. Growth past it fails, and so does a new file above the ceiling.
  - Verify: a dropped entry for `StackAllocSafetyAnalyzer.cs` fails with `573 lines, allowed 400`.
- [x] B-7b Retire `scripts/violation-scan.sh`
  - Approved by the maintainer.
  - The four patterns are `DateTime.Now`, `new HttpClient`, `async void`, and `.Result`. Each has an E128 analyzer owner, so the script only added a second way to find the same call.
  - The scan script, the `stop-violations` hook, and their two hook cases are gone. The `Stop` entry left `.claude/settings.json`, and the script catalog, the phrase table, the CLI reference, and the weekly-learner agent no longer name either file.
  - Verify: `scripts/hook-test.sh` reports 76 of 76 cases and its coverage loop passes over the remaining hook files.
- [x] B-8a Gate `docs/` freshness
  - `DocumentationTests` checks three claims over the hand-written pages: a relative link resolves, a cited `scripts/` path exists, and a cited rule ID is in the release metadata.
  - The check found no defect in the current pages.
  - Verify: a seeded dead link and `E128999` in `docs/index.md` fail with the file and line. Restoring the file passes 3 of 3.
- [x] B-8b Remove `tests/Net10Consumer/`
  - Approved by the maintainer.
  - The directory held no tracked file, only ignored `bin/` and `obj/` output, and it was absent from the solution. The removal deletes no tracked path.
  - Verify: no file in the repository names `tests/Net10Consumer/` except the two plan documents that record its removal.
- [x] B-9 Make `scripts/check.sh` refuse a second concurrent run
  - Two runs share the artifacts tree, so the second build corrupts the first.
  - `check.sh` takes `.claude/tmp/check.lock` before the first step. It reclaims a stale owner, and the exit trap removes the directory.
  - The lock shape copies `lock_ledger` in `scripts/tdd-track.sh`.
  - Verify: a lock owned by pid 1 exits 1 with `already running as pid 1` before any step runs. A lock owned by a dead pid is reclaimed, and the full gate passes 14 of 14.
