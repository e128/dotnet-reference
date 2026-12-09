# Roadmap
*Updated: 2026-12-09T03:00:15Z*

Unplanned work awaiting a plan.

An analyzer candidate carries the shape, the register score, and the code fix.
A coverage gap carries the shape, the gap, and the site. The open register lives
in [index.md](../lode/dotnet/analyzer-candidates/index.md), and every declined
shape lives in
[skipped-decisions.md](../lode/dotnet/analyzer-candidates/skipped-decisions.md).

## Active

- [Agent hardening](agent-hardening/agent-hardening-plan.md)
  - **Added:** 2026-12-08T18:55:37Z
  - **Scope:** close the gap between the compile-time gate and semantic defects in the analyzer package. The plan covers pull request CI, fixer test strictness, guard hooks, release metadata, a corpus behavior net, structural invariants, instruction debt, and deeper test techniques.
  - **Phase:** Phases 0 to 5 are complete. The audit agent, the `/yeet` wrapper, the model preflight, and the duplicate-phrase scan landed. Phase 6 holds P6-1 (property modes in `tools/`) and P6-4 (branch floor of 85 against a measured 85.99). P6-2 stays blocked by a Stryker defect that ignores the mutate filter, and the latest release is still 5.2.0. P6-3 stays blocked because the Agent tool cannot start a subagent in this environment. The backlog is complete except B-1, which is deferred.
  - **Backlog:** category and folder agree by test, the package edges are frozen, source files are ratcheted at 400 lines, and the `docs/` pages are checked for links, scripts, and rule IDs. The no-op fixers state their real reason, the seven infixed analyzer types are renamed, and `violation-scan.sh` and its hook are gone.
  - **Source:** the 2026-12-08 hardening audit. Evidence lives in [agent-hardening-context.md](agent-hardening/agent-hardening-context.md).

## Waiting

- None.

## Closed

### Conditional fixer candidate
- **Added:** 2026-12-04T12:38:07Z
- **Closed:** the 2026-12-07 fixer ships in `FunctionPointerTypeCodeFixProvider`.
- **Source:** the 2026-12-04 re-review. E128200 (`delegate*` in a field,
  parameter, return, or local) can carry a fixer once the rule proves the
  pointer never reaches native code, because a delegate at a native boundary
  recreates the E128128 unrooted-delegate hazard. The prior eleven
  candidates are settled: nine implemented, E128162 and
  E128193 demoted to declines.
- **Outcome:** the native-escape proof is the reference shape. The fix accepts
  a local whose every reference is a direct invocation, and declines every
  local that reaches another local, a method argument, a field, or a return.
  That proof covers the local case, which is the only case where a delegate
  type keeps the signature unchanged. See
  [Code fixers: other](../lode/decisions/code-fixers-other.md).
