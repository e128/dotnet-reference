# Harness Image Gen Hardening Candidates
*Updated: 2026-12-25T16:50:30Z*

Code fix patterns and analyzer friction captured during `harness-image-gen`
Hardening on 2026-12-25. Review findings are also in the plan's `untangle`
captures and the shared register captures.

## Verdict

| # | Shape | Score | Disposition |
|---|-------|-------|-------------|
| 1 | `Process.Kill(entireProcessTree: true)` catch omits documented exception types | 4/5 | new |
| 2 | Containment prefix appends separator to an untrimmed root | 3/5 | new |
| 3 | Post-kill exit grace wait cannot use an unlinked timeout token | 3/5 | new, analyzer friction |

Each score is frequency (0-2), coverage gap (0-1), expressibility (0-1), and value (0-1).

## Candidate 1: Process.Kill Full Exception Surface

**Score**: 4/5. Frequency 1, coverage gap 1, expressibility 1, value 1.

`DrawThingsImageSynthesisClient` caught only `InvalidOperationException` and `Win32Exception`
around `process.Kill(entireProcessTree: true)`. The documented exception set also includes
`NotSupportedException` and `AggregateException`, so a failed tree kill could escape
cancellation handling.

**Rule sketch**: Report a `catch` around `Process.Kill(true)` whose filter omits any of
`InvalidOperationException`, `Win32Exception`, `NotSupportedException`, or
`AggregateException`, unless a surrounding catch-all handles them. Skip a catch-all exception
handler and skip non-tree kill. No existing rule owns the `Kill(bool)` exception surface.

**Fixer sketch**: Extend an existing `or` exception filter with the missing documented types.
Behavior stays the same except the logged warning path now handles the documented failures.

**Source**: `session review 2026-12-25` (`harness-image-gen` Hardening, `src/WatchEngine.Core/Synthesis/DrawThingsImageSynthesisClient.cs`).

## Candidate 2: Containment Root Trailing Separator

**Score**: 3/5. Frequency 1, coverage gap 1, expressibility 1, value 0.

`SynthesisOutputRoot` built `resolvedRoot + Path.DirectorySeparatorChar`, so a root ending in
a separator formed a doubled separator and rejected every path beneath it. A filesystem root
has the same edge. E128263 owns a `StartsWith` with no separator; this is the adjacent
normalization shape.

**Rule sketch**: Report a containment prefix built from a root expression plus
`Path.DirectorySeparatorChar` when the root is not normalized or may equal a filesystem root.
Skip expressions already passed through a shared containment helper. E128263 owns the
missing-separator case.

**Fixer sketch**: Normalize with `Path.EndsInDirectorySeparator` before appending, or direct
the fix to `Pug.Core.FilePathContainment.IsInside` when the compilation references it. The
shared helper resolves symlinks and handles root and trailing separators.

**Source**: `session review 2026-12-25` (`harness-image-gen` Hardening, deleted `SynthesisOutputRoot.cs`).

## Candidate 3: Post-Kill Grace Wait Timeout Friction

**Score**: 3/5. Frequency 1, coverage gap 1, expressibility 1, value 0.

The Draw Things client waits up to five seconds for a killed process to exit before deleting
its temporary file. A grace wait that ignores the already-cancelled caller token makes
E128424 report the timeout source as unlinked; linking the caller token makes the wait cancel
immediately, and E128368 then requires a cancellation catch filter that checks both tokens.
The code keeps the linked wait and filtered catch so caller cancellation stays prompt.

**Analyzer sketch**: Let E128424 exempt a timeout source on a grace wait that follows a caught
cancellation and whose result is immediately followed by `ThrowIfCancellationRequested`, or
provide a shared helper. E128368 stays valid for ordinary cancellation loops. No fixer: the
policy belongs to the analyzer.

**Source**: `session friction 2026-12-25` (`harness-image-gen` Hardening, `src/WatchEngine.Core/Synthesis/DrawThingsImageSynthesisClient.cs`).

## Not Promoted

- MCP `Destructive = false` on a writing tool: captured as a review pattern; not reliably
  expressible without interprocedural file-write analysis.
- Leading `~/` in a configured process path: captured; the value arrives through options
  binding, so a literal-only analyzer would miss the configured path.
- Tool local temp-output move: captured; process argument wiring is too indirect for a sound
  AST shape.

## Related

- [Analyzer Candidates Index](./index.md)
- [Settled Catalog](./catalog.md)
