# Code Fixer Promotions Plan
*Updated: 2026-12-04T15:02:25Z*

Ship seventeen code fixers that the 2026-12-04 re-review promoted out of the
fixerless set, and record the two verdict reversals. The re-review covered
every one of the 120 rules that report a diagnostic with no code action.
Four parallel reviewers re-verified the 110 confirmed declines and deep
reviewed the 11 conditional candidates from the 2026-12-03 audit.

The result: 17 promotions, 2 conditional candidates demoted back to declines
(E128162, E128193), 1 new conditional candidate (E128200), and 100 declines
reconfirmed. After the batch, 163 of 266 rules ship a fixer, 102 stay
declined, and 1 conditional candidate waits on its gate.

Every promotion passes the house bar: the rewrite deletes a provably dead or
bypassing pattern, moves to the one compliant value the rule defines, inserts a
paired operation the analyzer already proves, or hoists a value whose
invariance the analyzer computes. No fixer invents a policy value, a
maintainer-owned name, or caller text. The evidence and per-rule verdicts
live in the [context](code-fixer-promotions-context.md).

## Scope

| Phase | Rule | Rewrite | Category | ID |
| ----- | ---- | ------- | -------- | -- |
| 1 | StringBuilder without capacity | `new StringBuilder()` becomes `new StringBuilder(count)` from the count the analyzer already computes | Performance | E128215 |
| 1 | Broad empty catch around `Assert` | Unwrap the try/catch into its try statements | Testing | E128172 |
| 1 | Constant-true weak TLS switch | Delete the `AppContext.SetSwitch` statement | Security | E128146 |
| 1 | `AesGcm` tag size below 16 | Replace the constant with 16, the API maximum | Security | E128149 |
| 1 | `X509VerificationFlags` weakening | Replace the constant with `NoFlags`, or delete the `\|=` statement | Security | E128266 |
| 1 | Event subscription with no unsubscribe | Append `publisher.Event -= handler;` to each declared dispose method | Reliability | E128176 |
| 2 | `Type.GetX` lookup inside a loop | Hoist into a local before the loop | Performance | E128207 |
| 2 | `new Regex` inside a loop | Hoist into a local before the loop | Performance | E128210 |
| 2 | `FileStream` without asynchronous I/O | Flip `useAsync` to `true`, or or-in `FileOptions.Asynchronous`, behind an awaited-async-call gate | Performance | E128190 |
| 2 | Dead field store | Delete the overwritten assignment when the right side is side-effect free | Reliability | E128250 |
| 3 | HTTP body read without a size bound | Insert `await content.LoadIntoBufferAsync(cap);` before the read | Security | E128227 |
| 3 | Decompression without an output bound | Track a total and throw past the cap | Security | E128267 |
| 4 | ConcurrentDictionary double lookup | `ContainsKey` plus indexer read becomes `TryGetValue` with an out local | Performance | E128208 |
| 4 | Comparer set built by a loop | `new HashSet(comparer)` plus the fill loop becomes a collection expression | Performance | E128226 |
| 4 | Options bound with no validation | Append `.ValidateDataAnnotations().ValidateOnStart()` when attributes exist | Design | E128179 |
| 4 | Managed or CNG direct instantiation | Replace the creation with the factory the analyzer already suggests | Security | E128142 |
| 5 | Sort operation inside a loop | Hoist the sort statement before the loop, behind a receiver-unchanged scan | Performance | E128068 |

Phase 1 fixers need no analyzer change. Phase 2 fixers need one small
analyzer addition each, and two of them share one hoist helper. Phase 3 adds
one configurable cap option per rule, following the shipped
`PoolRentCapacityGuardCodeFixProvider` option read. Phase 4 gates each
rewrite on a proof the analyzer must compute. Phase 5 is the largest gate and
the only cut line: drop E128068 if the receiver-unchanged scan grows beyond a
syntax-level mutation check.

## Success Criteria

- Each new fixer passes a test class through `CodeFixTestRunner` with one
  positive case per reported shape and one decline case per gate.
- Each new fixer inherits `E128CodeFixProviderBase`, validates every
  precondition before `RegisterCodeFix`, and never returns the document
  unchanged.
- Each fixer adds its rationale to the matching
  `lode/decisions/code-fixers-<category>.md` file.
- The README rule sections and the fixer tables reflect the new fixers, and
  `scripts/readme-table-diff.sh --analyzer` passes.
- E128162 and E128193 carry declined rationale in
  `lode/decisions/code-fixers-reliability.md`, and the roadmap conditional
  list names E128200 with its native-escape gate.
- The promoted set matches the reported set: a fixer registers for exactly
  the shapes it rewrites, and the analyzer keeps reporting the rest.
- `scripts/check.sh` passes after the final edit of each phase.
- One version bump lands before ship, per the analyzer release gate.

## Phases

### Phase 0: Verdict records

Move E128162 and E128193 from the conditional-candidate lists to the declined
entries in `lode/decisions/code-fixers-reliability.md`, with the review
reasons: the E128162 reorder is a semantic judgment the analyzer cannot prove
because some members stay legal after dispose, and the E128193 gate needs
whole-member alias-escape dataflow, where a wrong promotion introduces a
use-after-dispose. Add the E128221 near-miss note. Nullable unions block the
`is`-pattern one-token deletion, and the report covers every `Value` read.
Add E128200 to the roadmap conditional list with its native-escape gate. Run
`scripts/lode-check.sh` on every edited file.

### Phase 1: One-node rewrites and deletions

Six fixers with no analyzer change.

- E128215 `StringBuilderCapacityCodeFixProvider` under `Performance/`. The
  count helper `LoopCount.TryGetCount` already returns the expression text
  and accepts only a pure member chain. The only missing artifact is the
  decision record that accepts the lower-bound estimate.
- E128172 `SwallowedAssertionCodeFixProvider` under `Testing/`. Offer the
  unwrap only when the catch body holds no statements and no comment trivia.
  The analyzer already gates on a broad catch type, no `when` filter, no
  `throw`, and no `Assert.Fail` in the catch.
- E128146 `WeakTlsSwitchCodeFixProvider` under `Security/`. Register only for
  the two constant-true `AppContext.SetSwitch` calls the analyzer isolates.
  Protocol-literal and cast shapes stay declined.
- E128149 `AesGcmTagSizeCodeFixProvider` under `Security/`. Rewrite the
  constructor constant to 16. Extend to literal-sized tag buffers
  (`new byte[12]`, `stackalloc byte[12]`) only when the size is a literal.
  Computed sizes stay declined.
- E128266 `ChainVerificationFlagsCodeFixProvider` under `Security/`. Replace a
  constant weakening with `X509VerificationFlags.NoFlags`, or delete the `|=`
  statement. `RevocationMode.NoCheck` and the discarded-`Build` shapes stay
  declined.
- E128176 `EventUnsubscribeCodeFixProvider` under `Reliability/`. Register
  only for the named-handler shape where the publisher receiver is a
  non-static field. Decline lambda handlers. The `-=` is idempotent, so
  adding it to every dispose method is safe.

### Phase 2: Hoists, flips, and a dead-store deletion

Four fixers, each with one small analyzer addition.

- E128207 `ReflectionLookupHoistCodeFixProvider` and E128210
  `RegexInstanceHoistCodeFixProvider` under `Performance/`, built on one
  shared internal hoist helper shaped like
  `ReadonlyFieldLoopHoistCodeFixProvider`. The
  `LoopContext.ReferencesLoopVariable` already proves the hoisted expression
  is invariant. The fixer adds one gate the analyzer does not model: no
  assignment to any identifier the expression reads appears in the loop body.
  Derive unique local names like `StringConcatInLoopCodeFixProvider`, and
  offer no fix-all.
- E128190 `FileStreamUseAsyncCodeFixProvider` under `Performance/`. The
  analyzer gains a member-scope scan from the creation for an awaited async
  call on the same local, stopped at lambda and local-function boundaries.
  Without that signal the flip changes I/O scheduling with no payoff.
- E128250 `DeadFieldStoreCodeFixProvider` under `Reliability/`. Delete the
  reported assignment when its right side is a literal, identifier, or field
  access chain. Strengthen the side-effect test in `DeadFieldStoreAnalyzer` with a property
  and indexer exclusion, because a property read can carry a side effect.

### Phase 3: Bounded-body guards

Two fixers under `Security/`, each reading one new option with a safe
default, exactly like `PoolRentCapacityGuardCodeFixProvider` reads
`e128_pool_rent_max_capacity`.

- E128227 `HttpBodyBoundCodeFixProvider`. Insert the
  `LoadIntoBufferAsync(cap)` statement before the statement that encloses the read.
  Decline a read outside an awaitable context, an underivable receiver root,
  a field initializer, and a read that already has a `ContentLength` guard.
- E128267 `DecompressionBoundCodeFixProvider`. Introduce the total with a
  name-collision scan, add it after each `Write`, and throw with
  `ArgumentOutOfRangeException.ThrowIfGreaterThan`, which is the shape the
  \`HasThrowIfGreaterThan\` helper already accepts. Decline the `CopyTo`
  form and a `Write` count argument that is not an identifier or literal.

An oversized body throws instead of exhausting memory. That is
fail-closed by design and matches the accepted
`CertificateValidationBypassCodeFixProvider` direction.

### Phase 4: Proof-gated rewrites

Four fixers, each gated on a proof the analyzer must compute.

- E128208 `ConcurrentDictionaryTryGetValueCodeFixProvider` under
  `Performance/`. The analyzer gains a decline when the true body writes the
  map by any form beyond the indexer, and the fixer declines reads inside a
  lambda or local function. The key purity check mirrors the shipped
  receiver-call rule. Offer no fix-all, because two fixes in one member would
  both want the same out local.
- E128226 `ComparerSetCollectionCodeFixProvider` under `Performance/`. Gate
  on exactly one loop whose body is exactly the `Add` statement with the
  plain iteration variable, exclude `Add` inside a lambda, exclude `while`
  and `for` fills, and decline when `LanguageVersion` is below C# 12. Emit
  the explicit target type through `ToMinimalDisplayString`.
- E128179 `OptionsValidationCodeFixProvider` under `Design/`. The analyzer
  gains the existing-validation-attributes check over
  `System.ComponentModel.DataAnnotations` attribute types. The fixer
  resolves the DataAnnotations and hosting extension types by metadata name
  before it offers, and registers no fix when the package is absent. The fix
  covers only the attributes-present subset.
- E128142 `CryptoFactoryCodeFixProvider` under `Security/`. Hoist the
  the \`SuggestFactory\` logic into an internal static helper that
  returns a structured form instead of a display string. Fix only the
  parameterless form plus the int-key-size and `ECCurve` forms, and shrink
  the reported set to match: report only what the fix can repair. Reuse the
  shipped `RngServiceProviderCodeFixProvider` typed-declaration decline and
  extend it to field, property, and pass-through targets.

### Phase 5: Sort hoist (cut line)

E128068 `SortHoistCodeFixProvider` under `Performance/` hoists the sort
statement before the loop. The receiver-unchanged proof must cover add,
remove, index assignment, `Clear`, the receiver passed as any argument, and
property receivers, all over the loop body. Write that scan design first. If
the scan grows past syntax-level checks, stop here and leave the decline
recorded.

### Phase 6: Version bump and ship

Bump `<Version>` once for the batch with
`scripts/internal/version-bump.sh`, verify the release gate with
`scripts/internal/analyzer-release-check.sh`, and confirm the README audit
with `scripts/internal/readme-audit.sh`. Report the fixer list and the test
counts under Tests and Tooling in the PR description.

## Notable Verdict Reversals and Their Limits

- E128146, E128149, E128266: the analyzer folds the constant and names the
  exact bypass, so the fixer selects nothing. Each carries the accepted
  E128156 risk class: a peer or host that needed the weakened setting fails
  on the next operation. That is the stated purpose of each rule.
- E128145 stays declined: raising the KDF count breaks previously derived
  keys, so stored hashes stop verifying. Revisit only if the team accepts the
  E128150-style risk class for KDF floors.
- E128228 stays declined: flipping token validation on without issuer,
  audience, and signing-key policy makes every token fail.
- E128221 stays declined: dropping `.Value` in a nullable-union context turns
  a throw into a false branch, an exception-policy change.
- E128200 becomes the one conditional candidate: a local-only delegate
  swap is mechanical, but the rule must first prove the pointer never
  reaches native code.

## Related

- [Context](code-fixer-promotions-context.md): re-review method, verdict
  tables, and house precedents.
- [Previous audit](../code-fixer-gaps/code-fixer-gaps-plan.md): the 2026-12-03
  audit this plan promotes from.
- [code-fix-patterns.md](../../lode/dotnet/analyzers/code-fix-patterns.md):
  trivia handling and fix-all behavior.
- [release-tracking.md](../../lode/dotnet/release-tracking.md): version bump
  and gate procedure.
