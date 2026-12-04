# Roadmap
*Updated: 2026-12-04T04:14:07Z*

Unplanned work awaiting a plan.

An analyzer candidate carries the shape, the register score, and the code fix.
A coverage gap carries the shape, the gap, and the site. The open register lives
in [index.md](../lode/dotnet/analyzer-candidates/index.md), and every declined
shape lives in
[skipped-decisions.md](../lode/dotnet/analyzer-candidates/skipped-decisions.md).

## Active

No active roadmap item.

## Waiting

### Conditional fixer candidates
- **Added:** 2026-12-03T22:51:22Z
- **Source:** the same audit. Each rule can carry a fixer once one gate
  lands, listed in the Deferred Candidates table of the plan: E128208, E128215,
  E128142, E128227, E128267, E128179, E128162, E128193, E128068, E128190,
  E128226.
- **Trigger:** promote candidates one at a time, each with its own analyzer
  addition and decision record.
