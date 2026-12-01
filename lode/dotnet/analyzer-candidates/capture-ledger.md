# Analyzer Candidates: Capture Ledger
*Updated: 2026-12-01T03:51:52Z*

A capture records a correction before anyone scores it. The same shape counts
up, and the third capture opens a roadmap item. A C# capture lands here. A
Nushell or Markdown capture stays in the consumer repository ledger.
The open register lives in [index.md](index.md).

### Captured: Confine a joined path by checking the resolved result (1/3): score pending
> **Key**: `confine-a-joined-path-by-checking-the-resolved-result-never-b`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Confine a joined path by checking the resolved result. Never flatten the leaf with Path.GetFileName, which silently retargets a multi-segment leaf.
> **Why**: A caller that passes a relative subpath such as images/a.png needs that subpath preserved. GetFileName turns it into a.png and the read or delete lands on a different file while the guard reports clean.
> **Source**: `correction 2026-11-11T14:26:32Z`, occurrence 1 of 3

### Captured: A link-aware containment check misses a symlinked occupant (1/3): score pending
> **Key**: `a-link-aware-containment-check-reports-a-symlinked-occupant-a`
> **Class**: `design`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: A link-aware containment check reports a symlinked occupant as absent. A name picker needs a separate is-occupied test that treats an escaping path as taken.
> **Why**: ExistsInside and ResolveInside both resolve links. A collision loop therefore sees a name taken by an escaping symlink as free. The later ResolveInside throws instead of advancing the suffix. FilePathContainment.IsOccupied answers the name-picker question.
> **Source**: `correction 2026-11-11T16:38:12Z`, occurrence 1 of 3

### Captured: Keep probe classes out of library code (1/3): score pending
> **Key**: `never-write-a-probe-or-scratch-class-into-real-library-code-a`
> **Class**: `design`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Never write a probe or scratch class into real library code. Analyzer probes belong in dotnet-reference tests.
> **Why**: A consumer repository is only a client of the E128 analyzers. A scratch class in src/ ships in the library if forgotten, and it puts analyzer research in the wrong repo. Put the probe in dotnet-reference as a unit test instead.
> **Source**: `correction 2026-11-12T02:18:06Z`, occurrence 1 of 3

### Captured: A comment must state only behavior the body shows (1/3): score pending
> **Key**: `a-member-summary-or-code-comment-must-state-only-behavior-the`
> **Class**: `style`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: A member summary or code comment must state only behavior the body shows. Never assert a thread-safety or pass-ordering guarantee that no code or citation backs.
> **Why**: An uncited comment claim hid a divergence for a whole plan. A parser summary promised a per-call parser while the field was static. An extractor comment said every later pass read the flattened tree while the next statement read the raw HTML. A reader trusts the claim and misses the real behavior.
> **Source**: `correction 2026-11-12T13:50:47Z`, occurrence 1 of 3

### Captured: Return an explicit Result for an expected failure instead of throwing (1/3): score pending
> **Key**: `return-an-explicit-result-for-an-expected-failure-instead-of-`
> **Class**: `design`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Return an explicit Result for an expected failure instead of throwing
> **Why**: Railway-oriented programming keeps the happy and unhappy paths linear and composable, and a thrown exception hides the failure from the signature
> **Source**: `correction 2026-11-13T03:36:51Z`, occurrence 1 of 3

### Captured: Replace a repo-wide analyzer relaxation with a scoped suppression on the one declaration that needs it (1/3): score pending
> **Key**: `replace-a-repo-wide-analyzer-relaxation-with-a-scoped-suppres`
> **Class**: `design`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Replace a repo-wide analyzer relaxation with a scoped suppression on the one declaration that needs it
> **Why**: Turning ca1815, ca2231, and ss017 to none in .globalconfig lets one union declaration compile. It also drops the struct equality guards for every value type in the repo. A pragma around the union declaration restores the guard everywhere at the cost of three lines.
> **Source**: `correction 2026-11-13T11:54:14Z`, occurrence 1 of 3

### Captured: Audit rules that a new runtime band makes redundant (1/3): score pending
> **Key**: `when-a-language-or-runtime-band-lands-audit-the-installed-e12`
> **Class**: `design`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: When a language or runtime band lands, audit the installed E128 rule set. Record each rule that the new mechanism makes redundant for removal.
> **Why**: A rule that guards a shape the new API removes becomes permanent noise. The net11 band replaces the hand-rolled process capture, so E128160 guards a shape that cannot be written once Process.RunAndCaptureText is adopted. The audit keeps the rule set shrinking as the platform grows.
> **Source**: `correction 2026-11-13T12:09:27Z`, occurrence 1 of 3

### Captured: A disposal analyzer must not flag a process-global instance that the owning library disposes at exit (1/3): score pending
> **Key**: `a-disposal-analyzer-must-not-flag-a-process-global-instance`
> **Class**: `design`, **Lang**: `cs`, **File**: `(consumer repository)`
> **Pattern**: IDISP004 must not fire on a deliberately discarded long-lived singleton handed back by a library factory
> **Why**: `XenoAtom.Terminal.Terminal.Initialize` returns the process-global `TerminalInstance`, and the library disposes it at process exit. The caller has no lifetime to own, and disposing it would tear down the terminal it just configured. The pragma is the correct answer today, so the rule adds a false positive on every global-instance factory.
> **Source**: `session friction 2026-11-14T17:51:00Z`, occurrence 1 of 3

### Captured: S109 and S2339 leave a small public constant table unbuildable (1/3): score pending
> **Key**: `s109-and-s2339-leave-a-small-public-constant-table-unbuildable`
> **Class**: `design`, **Lang**: `cs`, **File**: `(consumer repository)`
> **Pattern**: A value with an inherent number, such as a process exit code, must be expressible once in a public table
> **Why**: S109 wants each literal behind a named constant, S2339 forbids a public `const` member, and neither accepts the answer of the other. The workaround is a private const per value behind a public static property, which doubles the type for no behavior. Either S109 should skip a member whose declaration is the name, or S2339 should allow a const on a table type.
> **Source**: `session friction 2026-11-14T18:20:00Z`, occurrence 1 of 3

### Captured: When a control is replaced with a different type, delete or retarget every style selector that named the old type (1/3): score pending
> **Key**: `when-a-control-is-replaced-with-a-different-type-delete-or-re`
> **Class**: `design`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: When a control is replaced with a different type, delete or retarget every style selector that named the old type
> **Why**: A selector on the removed type matches nothing after the swap, so its layout fix stops applying silently and no build error reports it
> **Source**: `correction 2026-11-23T16:25:33Z`, occurrence 1 of 3

### Captured: Scope a resource cap to the pipeline that needs it; a user-invoked path that shares the reader must not inherit the indexing cap (1/3): score pending
> **Key**: `scope-a-resource-cap-to-the-pipeline-that-needs-it-a-user-inv`
> **Class**: `design`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Scope a resource cap to the pipeline that needs it; a user-invoked path that shares the reader must not inherit the indexing cap
> **Why**: A 600-page PDF converted to an empty file reported as Converted because ReadDocumentAsync reused the indexing read. Give the shared reader an explicit scope (extraction vs conversion) instead of one behavior for every caller.
> **Source**: `correction 2026-11-27T03:59:56Z`, occurrence 1 of 3

### Captured: A regex that scans untrusted input must bound backtracking: no nested quantifier, exclusive alternation branches, and a timeout or NonBacktracking (1/3): score pending
> **Key**: `a-regex-that-scans-untrusted-input-must-bound-backtracking-no`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: A regex that scans untrusted input must bound backtracking: no nested quantifier, exclusive alternation branches, and a timeout or NonBacktracking
> **Why**: A nested or ambiguous quantifier explores exponential splits on crafted input, so one request burns a worker thread. Rewrite the pattern, add an atomic group, or pass RegexOptions.NonBacktracking.
> **Source**: `correction 2026-11-27T15:49:31Z`, occurrence 1 of 3

### Captured: Private helpers declare the concrete collection type (List<T>, string[]) instead of IReadOnlyList<T> when one concrete type flows through them (1/3): score pending
> **Key**: `private-helpers-declare-the-concrete-collection-type-list-t-s`
> **Class**: `style`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Private helpers declare the concrete collection type (List<T>, string[]) instead of IReadOnlyList<T> when one concrete type flows through them
> **Why**: CA1859 is error-level and fires on an interface-typed return or parameter that only ever sees one concrete type. Record and public surfaces keep IReadOnlyList; private plumbing takes the concrete type so the build stays clean.
> **Source**: `correction 2026-11-28T02:11:38Z`, occurrence 1 of 3

### Captured: After a plan shrinks a shared test fixture, run every test class that reads it, not only the class the plan's acceptance rows name (1/3): score pending
> **Key**: `after-a-plan-shrinks-a-shared-test-fixture-run-every-test-cla`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: After a plan shrinks a shared test fixture, run every test class that reads it, not only the class the plan's acceptance rows name
> **Why**: Hardening caught CycleDetectionTests.AllAssemblies_MatchExpectedCount asserting 16 against a 15-entry fixture; Refine ran only ProjectBoundaryTests and the renderer classes, so a red test survived four phases
> **Source**: `correction 2026-11-30T03:16:53Z`, occurrence 1 of 3

### Captured: Match the source tool's color metric when porting a fuzz tolerance: compare the combined distance, because a per-channel test accepts any pixel that differs by the full tolerance in every channel (1/3): score pending
> **Key**: `match-the-source-tool-s-color-metric-when-porting-a-fuzz-tole`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Match the source tool's color metric when porting a fuzz tolerance: compare the combined distance, because a per-channel test accepts any pixel that differs by the full tolerance in every channel
> **Why**: A per-channel test reaches about 1.7 times farther in color space than ImageMagick's combined fuzz, so a port that keeps the old percentage floods where the original stopped
> **Source**: `correction 2026-11-30T22:56:50Z`, occurrence 1 of 3
