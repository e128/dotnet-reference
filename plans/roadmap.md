# Roadmap
*Updated: 2026-12-29T01:50:37Z*

Unplanned work awaiting a plan.

An analyzer candidate carries the shape, the register score, and the code fix.
A coverage gap carries the shape, the gap, and the site. The open register lives
in [index.md](../lode/dotnet/analyzer-candidates/index.md), and every declined
shape lives in
[skipped-decisions.md](../lode/dotnet/analyzer-candidates/skipped-decisions.md).

## Active

None.

## Waiting

- Agent hardening follow-ups
  - **Added:** 2026-12-09T15:11:58Z
  - **Scope:** the items deferred from the 2026-12-09 agent hardening audit. The first pass landed the Release build, the hook wrapper guards, descriptor invariants, the severity reason gate, the strict-warning ratchet, fixer convergence, concurrent corpus analysis, the helper ban, and the runtime and security wiring.
  - **Items:**
    - Source smoke run. Compile the repository `src/` tree once and assert that no analyzer throws. The corpus run covers four files only.
    - Lock files and image digests. Commit `packages.lock.json`, run locked restore in CI, and pin the Docker base images by digest.
    - Mutation sample. Retry after Stryker fixes the mutate filter. The installed 5.2.0 ignores every filter form. See [mutation.yml](../.github/workflows/mutation.yml).
    - Property tests for path containment and fixer syntax. Extract the pure predicates, then generate adversarial path pairs and syntax shapes with CsCheck.
    - Judgment eval harness. Build `tools/agent-evals/` with six seeded cases and drive it through the Agent tool, `claude -p`, or `opencode run`. The seed cases live in `lode/infrastructure/agent-eval-seeds.md`. This closes P6-3.
    - Split monoliths. Reduce `GeneratedRegexHelpers.cs`, `RecursiveDeleteRootAnalyzer.cs`, `UnvalidatedJwtIdentityAnalyzer.cs`, `PathContainmentPrefixAnalyzer.cs`, and `FipsSymbolHelpers.cs` below 700 lines.
    - OpenTelemetry traces and metrics. The web app now returns problem details. It has no trace or metric export.
    - CI parallel split. Measure whether separate Release and coverage jobs beat the sequential build.
    - Descriptor literal factory (B-1, deferred). Replace the 316 descriptor literals with a typed factory only if a second invariant needs it or the literals drift again.
  - **Source:** the 2026-12-09 hardening audit and the implementation pass. Blocked items P6-2 and P6-3 also live in [agent-hardening-tasks.md](agent-hardening/agent-hardening-tasks.md).

- Hardening audit 2026-12-22 follow-ups
  - **Added:** 2026-12-29T01:45:48Z
  - **Scope:** remaining valid items from `plans/2026-12-22T234147Z-hardening-audit-report.md` (removed after this move).
  - **Items:**
    - A6-1 hosted half. Confirm the live ruleset and apply `lode/infrastructure/branch-protection-runbook.md`. This is an external action.
    - A1-5. PublicAPI baseline files stay stale and RS0016/RS0017 stay off. Changing either needs approval.
    - A3-2. Stub conformance covers `tests/E128.Analyzers.Tests/TestStubs.cs` only, with 80 known drift entries.
    - A3-5. Decline allowlist reasons are not checked by a gate.
    - A3-8. A stale dogfood row still passes.
    - A3-12. The TRX test-count floor exists but CI does not run it.
    - A3-13. Three type-level rules need multi-part partial tests.
    - E128062 rule gap. `TestReferences.Net80Consumer` and `Net90Consumer` use a constructor form the rule does not detect.
    - Ratchet-marker gap. A `# ratchet-approved:` line added in the same change can approve its own growth.
    - A8-5/A8-7/A8-11. Ratchets block growth but do not force shrinkage. Consumer false positives and assertion strength remain partly addressed.
  - **Source:** the 2026-12-22 hardening audit report repair-pass status.
