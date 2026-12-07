# Roadmap
*Updated: 2026-12-07T18:40:57Z*

Unplanned work awaiting a plan.

An analyzer candidate carries the shape, the register score, and the code fix.
A coverage gap carries the shape, the gap, and the site. The open register lives
in [index.md](../lode/dotnet/analyzer-candidates/index.md), and every declined
shape lives in
[skipped-decisions.md](../lode/dotnet/analyzer-candidates/skipped-decisions.md).

## Active

- None.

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
