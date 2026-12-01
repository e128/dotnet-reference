# Roadmap
*Updated: 2026-12-01T03:21:31Z*

Unplanned work awaiting a plan.

An analyzer candidate carries the shape, the register score, and the code fix.
A coverage gap carries the shape, the gap, and the site. The open register lives
in [index.md](../lode/dotnet/analyzer-candidates/index.md), and every declined
shape lives in
[skipped-decisions.md](../lode/dotnet/analyzer-candidates/skipped-decisions.md).

## Active

No active roadmap item.

## Waiting

Every gap from the comment sweep is either fixed or recorded as a deliberate limit in [Decision Records](../lode/decisions/summary.md). The items below came from the E128269 session and wait for a plan.

### Workflow and Container Items

Workflow conditions and file paths were checked. Analyzer defects still need verification.

- `.github/workflows/publish.yml` has no `concurrency` group. Two pushes with the same package version can both pass the absence check and race to push. The race is plausible and not reproduced. Design a queue, not cancel-in-progress, because a release needs every version published.
- `Directory.Build.props` applies defaults when `PublishAot` is true, and no project declares it. The group is an opt-in that `lode/dotnet/performance.md` documents, so it is not dead. Keep it or remove it with the documentation.

### Analyzer Review Items

The saved `/mr-sparkle` review is gone, so these items come from a read of the code. Each is unreproduced. Write a failing test first.

- `EnumIfElseChain` fix: a `break` that leaves a loop now leaves only the switch. The fix keeps the first condition's subject and drops a different subject in a later branch. Locals declared in two branches collide in the switch scope. A body that ends in an `if` with two returning arms gets an unreachable `break`.
- `StaticNumericIncrement` fix: `x -= a + b` becomes `Interlocked.Add(ref x, -a + b)` because the negation has no parentheses. The remove-`static` fix breaks any other static member that uses the field, and it removes `static` from every declarator in a multi-declarator field.
- `StaticNumericIncrement` analyzer: `uint`, `ulong`, `short`, `decimal`, and `x = x + 1` may be false negatives. A mutation in a static constructor may be a false positive.

### Tooling Items

- `.tdd/test-registry.json` records a baseline for every test. The tool documentation calls for a committed registry, so the file stays. Revisit if its size hurts review.
- `scripts/tdd-track.sh analyze` exits 0 for a timed-out, aborted, or errored test because only `Failed` counts. Decide whether those outcomes fail the run.

The await-receiver and unparenthesized-negation shapes stay one candidate in [index.md](../lode/dotnet/analyzer-candidates/index.md). No compile-time rule can see the parent of the replaced node.
