# Agent Hardening Context
*Updated: 2026-12-08T19:22:42Z*

Evidence, decisions, and rejected alternatives behind
[agent-hardening-plan.md](agent-hardening-plan.md).

## Problem

The repository is a compiler-enforced style guide. Deny-by-default analyzers,
`TreatWarningsAsErrors`, a frozen project graph, and a release gate stop code
that fails to build. The dominant remaining defect class is a change that
compiles and behaves wrongly. That class lives in the analyzer package itself.

The history supports the claim. 29 of the last 40 `fix` commits touch analyzers
or fixers. The regression ledger holds two events, and both are fixer defects.
The shipped defect catalog in
[lode/dotnet/analyzers/code-fix-failure-modes.md](../../lode/dotnet/analyzers/code-fix-failure-modes.md)
records twelve failure modes, each from a real defect.

An agent adding a rule must keep several invariants that no compiler checks:
the fixer matches the analyzer, the fixed code warns nothing, the decline
branch covers the collection, the analyzer has one shared helper, and the
release tables agree with the source. This plan makes each of those invariants
executable.

## Verified Evidence

Measurements were taken on 2026-12-08 against commit `7af3239b`.

| Claim | Evidence |
| --- | --- |
| Fixer tests ignore compiler warnings | `tests/E128.Analyzers.Tests/CodeFixTestRunner.cs:26` never sets `CompilerDiagnostics`. The library default is `Errors`. 0 tests set `Warnings`. |
| The gap caused a real escape | `code-fix-failure-modes.md`, section "Removed Exhaustiveness". `CS8509` passed `CSharpCodeFixTest` and failed a consumer build. |
| Decline tests are uneven | 70 of 178 providers have no `NoFixAsync` call. 48 of those hold a decline return beyond the universal null guard. The upper bound is 48. |
| `NoFixAsync` itself is sound | It fails when a provider registers a no-op, so the defect class is caught wherever a decline test exists. Do not "fix" this helper. |
| Four fixer tests disable all compiler checks | `CompilerDiagnostics.None` appears at 87 sites in 71 files. The four code-fix files where the fixed document is never compile-checked are `DllImportToLibraryImportCodeFixTests.cs`, `RuntimeRegexToGeneratedCodeFixTests.cs`, and two `TaskFromResultSyncIo` and `DllImport` branch-coverage files. |
| The fixed state runs one analyzer | `CodeFixTestRunner.cs:24` builds `CSharpCodeFixTest<TAnalyzer, TFixer>`. The only all-analyzer run is `FipsGeneratedCodeTests.cs:26`. A fix can clear one rule and trip another. |
| Coverage gates lines only | `.github/workflows/ci.yml:113` sets `--min-line` and `--min-assembly`. `coverage-areas.sh` prints branch rates but has no branch floor. |
| Test naming is inconsistent | 316 files match `*BranchCoverage*`. 42 analyzers have no same-named test file. |
| Pull requests get no hosted check | `.github/workflows/ci.yml:4` runs on `push` to `main` and `workflow_dispatch` only. |
| Hosted run cost | CI run `48094302104`: `Format + Build + Test` 7m37s, `Lint + Scan` 34s. |
| Local gates are missing from CI | CI does not run `comment-scan.sh`, `rule-count.sh --check`, `readme-table-diff.sh`, `coverage-areas.sh --self-test`, or `suppression-scan.sh`. |
| Guard hooks fail open and miss commands | Probe: `git commit -m x`, `grep -i -r foo .`, `find . -delete`, and `python -c pass` each exit 0. Malformed JSON also exits 0. |
| One hook is dead on Claude Code | `.claude/hooks/pre-tool-use-guard` was not referenced by `.claude/settings.json`. P2-3 deletes it and blocks a shell edit of the file instead. |
| Permission tiers disagree | `.claude/settings.json` holds 21 deny entries. `opencode.json` holds 3 ask entries and allows shell and edit broadly. |
| Only one hook has behavior tests | `scripts/hook-test.sh:8` drives `block-raw-commands`. Ten hook files exist. |
| Removed rule IDs count as shipped | `analyzer-release-check.sh:196` matches every row. `AnalyzerReleases.Shipped.md` has removed sections at lines 235, 320, and 432. |
| Category and severity are not compared | The release check reads IDs only. `readme-table-diff.sh` checks the ID set and the Code Fix column. |
| The architecture baseline loads one assembly | `tests/Architecture.Tests/ArchitectureBaseline.cs:11` loads `E128.Reference.Core`. `ProjectReferenceBaseline.cs:24` loads six. |
| Shared helpers are copied | `Implements` in 5 analyzers, `IsDisposable` in 6, `IsTaskLike` in 5, `Unwrap` in 24 files. `TaskTypes.IsTaskOrValueTask` already exists at `src/E128.Analyzers/TaskTypes.cs:15`. |
| The comment ban misses trailing comments | `scripts/comment-scan.sh:35` anchors at line start. 8 live trailing comments exist, for example `MultiStringEqualsOrChainCodeFixProvider.cs:159`. |
| The descriptor sweep covers one assembly | `SupportedDiagnosticsCoverageTests.cs:22` reads `typeof(GeneratedRegexAnalyzer).Assembly`. |
| README drift has no gate | `scripts/readme-table-diff.sh` is called only by `scripts/internal/readme-audit.sh:102`. |
| A gate self-test never runs | `scripts/coverage-areas.sh:573` defines `--self-test`. No script or workflow calls it. |
| Two gates violate the tooling rule | `scripts/tdd-track.sh` is 1,158 lines. `scripts/coverage-areas.sh` is 656 lines. |
| Always-loaded context is large | `AGENTS.md` 127 lines, `.claude/rules` 376, `prompts/SystemPrompt.txt` 278. Catalog descriptions total 25,137 characters. |
| Rules are duplicated across tiers | The Rust and Go ban appears in `SystemPrompt.txt:36`, `AGENTS.md:63`, and `tooling-home.md`. The ConfigureAwait policy appears in three places. |
| Shipping has two paths | `.claude/skills/yeet/SKILL.md` is 228 lines with 7 Bash blocks. `scripts/verify-and-ship.sh` is the tested path. |
| A stale probe tree remains | `tests/Net10Consumer/` holds only ignored `obj/` output. It is absent from `E128.Reference.slnx`. |
| Seven rules carried release metadata drift | The new gate found E128003 and E128004 on category, E128071 and E128075 on severity, and E128187, E128197, and E128324 on severity. Unshipped Changed Rules now records each correction. |
| Four no-op fixers cite a false convention | `ConstructorNewDiRegisteredCodeFixProvider.cs:11` says every analyzer has a paired provider. 178 providers serve 318 rules. |

## Decisions

1. **Fixer behavior is checked in the test harness, not at runtime.** A fixer
   must not compile its own output during a user's code action. The test
   harness owns the postcondition.
2. **Warnings count as failures for a fixer that synthesizes code.** The
   consumer build sets `TreatWarningsAsErrors`. A global `Warnings` setting is
   not viable: the 2026-12-08 spike failed 355 of 1,233 fixer tests, because it
   also validates intentional warnings in the input snippet. The shared
   `CodeFixTestRunner.StrictWarnings` option applies the check to the
   high-risk accept cases. The remaining classes move over as their fixtures
   become warning-clean.
3. **The corpus snapshot is committed, not generated at run time.** A committed
   file makes an accidental behavior change reviewable in the diff.
4. **Pull request CI runs the `ci` job only.** Package guidance tests stay on
   `main` and release. The pull request check stays under ten minutes.
5. **Guard hooks stay in Bash for now.** A hook runs on every Bash tool call.
   `dotnet run` startup is too slow for that path. Phase 0 measures the latency.
   If the argument parser outgrows Bash, move it to `tools/` and publish a small
   native image.
6. **Consolidation follows the corpus net.** A shared helper move is invisible
   to per-rule tests. P4-1 starts after P3-1.
7. **A fix must not introduce another rule.** The canonical accept case for
   each fixer runs every E128 analyzer over the fixed text, not only the paired
   analyzer.
8. **No new suppressions.** A fixture that warns is fixed, or it records a
   per-test opt-out in test code, never a severity downgrade.
9. **The settings file is gated by an approval rule, not a hard block.** A hard
   block leaves no path for an authorized edit. Both harnesses ask on
   `Edit(.claude/settings.json)`, and the command guard blocks a shell edit.
10. **The metadata gate normalizes the legacy category spelling.** Early release
    rows use `Performance` instead of `E128-Performance`. The gate maps a bare
    name to the prefixed form, so the historical rows stay unchanged.
11. **Formal methods are rejected for this codebase.** The evidence is below.

## Rejected Alternatives

### TLA+ or Alloy

The repo has no concurrency protocol, no distributed state, and no retry
protocol. The analyzers run concurrently under the Roslyn contract, and the
shared caches are read-only or keyed by `Compilation`. The TDD classifier is a
pure function over five inputs. A table test enumerates its full domain, which
a model checker would rediscover at a higher cost. Apalache is healthy and fast
for small machines, but there is no machine to model.

### Lean 4

The only candidate is a short predicate such as path containment or semver
comparison. LeanCIL verifies existing CIL but excludes floats, exceptions,
interface calls, and recursion. The analyzers use all four. `lean-to-dot-net`
is a September 2026 project with one star and an unproven term-to-IL
translation. The proof cost exceeds the value of a 20-line predicate.

### Z3

Path containment and semver are decidable. However, a property test over
generated path pairs or version triples finds the same counterexamples at a
fraction of the cost. `Microsoft.Z3` on NuGet is 4.12.2 from 2023. Newer
packages ship only as GitHub release assets. Adopting it adds a supply chain
and a pin problem for no unique gain.

### Full mutation testing on every pull request

Stryker.NET 5.2.0 has a known .NET 11 problem. Its embedded Roslyn predates the
.NET 11 source generators, so a project that uses them scores 0 percent.
Mutation over more than 7,000 tests is also too slow for the pull request path.
A weekly sample on one analyzer family is the useful scope.

### Rewriting the guard hooks in C#

Every Bash tool call pays the startup cost. A file-based app starts slower than
the current script. The parse is a small argv problem that Bash handles with a
fixture table. Revisit only if the parser grows beyond a deny table and a
metacharacter check.

## Constraints

- Follow `AGENTS.md` for test order, approval, and branch policy.
- Do not add a `//` comment in `src/`. Record a constraint in `lode/decisions/`.
- Every analyzer or fixer behavior change needs a test and a release note.
- Keep the public analyzer surface stable unless the user approves a rename.
- Run `scripts/check.sh` after the final edit in each phase.
- Use `scripts/tdd-track.sh analyze` during a red-to-green loop.

## Open Questions

These do not block Phase 0. Each has a proposed default.

1. May the seven public analyzer types with the `E128` infix be renamed?
   Default: defer. Record the reason in `lode/dotnet/analyzers/`.
2. May the four no-op fixers be deleted?
   Default: defer until the user confirms no consumer relies on the lightbulb.
3. Is `prompts/SystemPrompt.txt` still the bootstrap layer?
   Default: keep the Lode contract, remove duplicated rules.
4. Should the corpus snapshot include the repository's own `src/`?
   Default: no. Use a curated corpus to avoid churn. Add a separate smoke run
   over `src/` without a snapshot.
5. Which package is the first Stryker sample?
   Default: `E128.Analyzers.Tests` against the reliability family.

## Related

- [Plan](agent-hardening-plan.md)
- [Tasks](agent-hardening-tasks.md)
- [Code Fix Failure Modes](../../lode/dotnet/analyzers/code-fix-failure-modes.md)
- [TDD Regression Tracking](../../lode/infrastructure/tdd-regression-tracking.md)
- [Code Generation Quality](../../lode/infrastructure/code-generation-quality.md)
