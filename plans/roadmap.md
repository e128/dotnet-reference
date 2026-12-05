# Roadmap
*Updated: 2026-12-05T18:24:24Z*

Unplanned work awaiting a plan.

An analyzer candidate carries the shape, the register score, and the code fix.
A coverage gap carries the shape, the gap, and the site. The open register lives
in [index.md](../lode/dotnet/analyzer-candidates/index.md), and every declined
shape lives in
[skipped-decisions.md](../lode/dotnet/analyzer-candidates/skipped-decisions.md).

## Active

- **Analyzer package adoption** (2026-12-05): ten third-party analyzer
  packages across security, performance, and reliability, plus the listing tag
  refresh. Plan and tasks live in
  [analyzer-package-adoption/](analyzer-package-adoption/analyzer-package-adoption-plan.md).

## Waiting

### Conditional fixer candidate
- **Added:** 2026-12-04T12:38:07Z
- **Source:** the 2026-12-04 re-review. E128200 (`delegate*` in a field,
  parameter, return, or local) can carry a fixer once the rule proves the
  pointer never reaches native code, because a delegate at a native boundary
  recreates the E128128 unrooted-delegate hazard. The prior eleven
  candidates are settled: nine promoted into the active plan, E128162 and
  E128193 demoted to declines.
- **Trigger:** promote when the analyzer gains a native-escape proof, each
  with its own decision record.
