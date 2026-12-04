# Code Fixer Gap Plan
*Updated: 2026-12-03T22:51:22Z*

Ship seven code fixers for rules that report without offering a fix, and
record the no-fix rationale for the rules that stay fixerless. The audit found
136 of 264 rules with a shipped fixer. The remaining 128 split into 7
mechanical fixes, 11 conditional candidates, and 110 confirmed declines. The
verdicts and their evidence live in the
[context](code-fixer-gaps-context.md).

The fixers change package behavior, so every fixer ships with a README update,
a decision record, and tests through `CodeFixTestRunner`. One version bump
covers the batch, because the release gate requires a bump when analyzer or
fixer sources change. No diagnostic descriptor changes, so
`AnalyzerReleases.*.md` stays untouched.

## Scope

| Step | Rule | Shape | Category | ID |
| ---- | ---- | ----- | -------- | -- |
| 1 | Accept-all certificate validation | Delete the callback assignment or the `SslStream` callback argument, which restores platform validation | E128-Security | E128156 |
| 2 | Deprecated RNG type | Replace `new RNGCryptoServiceProvider()` with `RandomNumberGenerator.Create()` | E128-Security | E128147 |
| 3 | SHA-3 family in a FIPS build | Name map `SHA3_256` to `SHA256`, `HMACSHA3_256` to `HMACSHA256`, `OaepSHA3_256` to `OaepSHA256` | E128-Security | E128150 |
| 4 | Rented buffer never returned | Wrap post-`Rent` statements in `try`, zero and `Return` in `finally` | E128-Reliability | E128270 |
| 5 | Semaphore wait with no finally release | Wrap post-`Wait` statements in `try`, `Release` in `finally` | E128-Reliability | E128175 |
| 6 | GCHandle with no `Free` | Wrap post-`Alloc` statements in `try`, `Free` in `finally` | E128-Reliability | E128189 |
| 7 | `ToCharArray` used only to index or iterate | Drop the call, which string indexing and enumeration already cover | E128-Performance | E128212 |

Step 3 excludes `Shake*` and `Kmac*`, which have no same-length SHA-2
counterpart. Steps 4 through 6 share one wrap shape, so they build on one
internal helper. Step 7 replaces the README decline, which cites caller
choice, because the analyzer reports exactly two shapes and neither carries a
choice.

## Success Criteria

- Each new fixer passes a test class through `CodeFixTestRunner` with one
  positive case per reported shape and one decline case per gate.
- Each new fixer inherits `E128CodeFixProviderBase`, validates every
  precondition before `RegisterCodeFix`, and never returns the document
  unchanged.
- Each fixer adds its decline and rewrite rationale to the matching
  `lode/decisions/code-fixers-<category>.md` file.
- The README rule sections and the fixer tables reflect the new fixers, and
  `scripts/readme-table-diff.sh --analyzer` passes.
- The no-fix rules carry a durable rationale in `lode/decisions/` after
  Phase 0, so the audit never needs re-deriving.
- `scripts/check.sh` passes after the final edit of each phase.
- One version bump lands before ship, per the analyzer release gate.

## Phases

### Phase 0: Durable no-fix records

Write the no-fix rationale for the 110 declined rules into the decision files
under `lode/decisions/`. The README already states most of them, but the
audit found no decision-record entry for E128167, E128169, E128173, E128179,
the eleven Unsafe rules, and the nineteen Security rules. Record each decline
under its category file with the one-line reason from the audit table. Also
record the 11 conditional candidates with their gate conditions, so a later
session can promote one without repeating the audit. Run
`scripts/lode-check.sh` on every edited file.

### Phase 1: Security fixers

Build three fixers under `src/E128.Analyzers.CodeFixers/Security/`, following
the shipped `FipsUnapprovedHashCodeFixProvider` (E128071) as the mechanical
swap precedent.

- E128156 deletes the accepting callback assignment, or drops the callback
  argument of the `SslStream` constructor. Register only for the
  constant-true shapes the analyzer isolates. The fix makes setups that accept
  self-signed certificates fail, which is the intended effect.
- E128147 replaces the deprecated constructor with
  `RandomNumberGenerator.Create()`. Register only for parameterless
  constructors and instances that do not flow into a concretely typed
  declaration. The type adds no members beyond its base, so every call site
  keeps working.
- E128150 maps the SHA-3 names to their SHA-2 counterparts. Skip `Shake*` and
  `Kmac*`. The digest values change, which breaks stored hashes and peers.
  That is the same accepted risk as the E128071 fixer, and the decision record
  states it.

### Phase 2: Reliability release fixers

Build three fixers under `src/E128.Analyzers.CodeFixers/Reliability/` around
one shared internal wrap helper. The shape mirrors
`FinallyBlockCleanupCodeFixProvider` (E128057): wrap every statement after the
acquisition through the end of the containing block in `try`, and release in
`finally`. Each analyzer already proves that the acquired value never leaves
the scope. Every fixer declines a `goto` that crosses the region.

- E128270 returns the rented buffer and zeroes it with
  `CryptographicOperations.ZeroMemory` in `finally`, matching the shipped
  E128110 zeroing fixer. Gate the zeroing call on the consumer compilation
  carrying the type, because it is absent before netstandard2.1.
- E128175 releases the semaphore in `finally`. The plain `Wait` and
  `WaitAsync` overloads always hold a permit on success, and the analyzer
  already skips the timeout overloads.
- E128189 frees the handle in `finally`.

Each promotion flips the README line from "No code fix" to the fixer, and
records the rationale in `lode/decisions/code-fixers-reliability.md`.

### Phase 3: Performance fixer

Build `ToCharArrayCodeFixProvider` under
`src/E128.Analyzers.CodeFixers/Performance/`. Replace `x.ToCharArray()` with
`x` as a foreach source, and drop the call when it is the receiver of an
element access. Both rewrites are behavior-preserving and always compile. The
fixer registers for exactly the two shapes the analyzer reports, so no
out-of-scope rewrite exists. Update the README decline and record the
rationale in `lode/decisions/code-fixers-performance.md`.

### Phase 4: Version bump and ship

Bump `<Version>` once for the batch with `scripts/internal/version-bump.sh`,
verify the release gate with `scripts/internal/analyzer-release-check.sh`,
and confirm the README audit with `scripts/internal/readme-audit.sh`. Report
the fixer list and the test counts under Tests and Tooling in the PR
description.

## Deferred Candidates

The 11 conditional candidates wait in the roadmap. Each needs one analyzer
addition or one policy default before a fixer can register:

| ID | Rule | Blocking condition |
| -- | ---- | ------------------ |
| E128208 | ConcurrentDictionary double lookup | Needs side-effect-free key proof, no key writes in the true body, and no out-variable fix-all |
| E128215 | StringBuilder without capacity | Needs a decision record that accepts a lower-bound estimate |
| E128142 | Managed or CNG direct instantiation | Needs a typed-declaration flow check |
| E128227 | HTTP body read without size bound | Needs a default cap constant |
| E128267 | Decompression without output bound | Needs a default cap constant and a total-variable introduction |
| E128179 | Options bound with no validation | Needs an existing-validation-attributes check in the analyzer |
| E128162 | Local used after explicit Dispose | Needs same-block straight-line proof, which the analyzer computes |
| E128193 | Disposable field overwritten in a loop | Needs an alias-escape proof in the analyzer |
| E128068 | Sort operation inside loop | Needs first-statement and receiver-unchanged proof |
| E128190 | FileStream without asynchronous I/O | Needs an async-consumption signal in the analyzer |
| E128226 | Comparer set built by a loop | Needs single-`Add`-body and no-escape proof |

## Related

- [Context](code-fixer-gaps-context.md): audit evidence and verdict tables.
- [new-analyzer-checklist.md](../../lode/dotnet/analyzers/new-analyzer-checklist.md):
  pre-flight checks for a new rule or fixer.
- [code-fix-patterns.md](../../lode/dotnet/analyzers/code-fix-patterns.md):
  trivia handling and fix-all behavior.
- [release-tracking.md](../../lode/dotnet/release-tracking.md): version bump
  and gate procedure.
