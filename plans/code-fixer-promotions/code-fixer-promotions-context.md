# Code Fixer Promotions Context
*Updated: 2026-12-04T15:02:25Z*

## Problem

The 2026-12-03 audit (see `../code-fixer-gaps/`) left 120 of 266 rules
without a fixer: 110 confirmed declines and 11 conditional candidates. This
re-review challenged every verdict before the next fixer batch.

## Method

Four parallel reviewers read the README rule sections, the analyzer sources,
the decision records, and the shipped fixer precedents. Three challenged the
declines with a keep-or-promote mandate. One deep reviewed the conditional
candidates against the analyzer source and produced a promotion assessment
per candidate.

The keep-or-promote bar: a decline stands only when every plausible rewrite
is a policy or design decision, changes a public contract or observable
mutation semantics, or invents caller text. A fixer that deletes a provably
dead pattern, moves to the one compliant value the rule defines, or inserts a paired
operation the analyzer already proves is promotable, even though it changes
runtime behavior on purpose.

## Verdict Summary

| Reviewer | Scope | Keep | Promote | Defer |
| -------- | ----- | ---- | ------- | ----- |
| Conditional candidates | 11 candidates | 0 | 9 | 2 |
| Security and Unsafe | 30 declines | 27 | 3 | 0 |
| Reliability and Performance | 61 declines | 57 | 4 | 0 |
| Design, Style, Testing | 18 declines | 17 | 1 | 0 |

## House Precedents That Settled Gates

- `PoolRentCapacityGuardCodeFixProvider` (E128070) reads a configurable cap
  option with a safe default fixer-side. This makes the recorded cap
  constants for E128227 and E128267 mechanical.
- `RngServiceProviderCodeFixProvider` (E128147) already declines a creation
  that flows into a concretely typed declaration. That is the recorded
  E128142 gate.
- `StringConcatInLoopCodeFixProvider` and
  `SearchValuesHoistingCodeFixProvider` ship without fix-all on purpose.
  Name collisions in batch fixes justify single-diagnostic fixers.
- Shipped hoist fixers invent unique local names. The audit objection that a
  hoist needs a caller-chosen name therefore does not block the E128207 and
  E128210 hoists.
- `LoopContext.ReferencesLoopVariable` already proves an expression reads no
  value that changes per iteration. That is the shared precondition for the
  hoist family.
- `CertificateValidationBypassCodeFixProvider` (E128156) deletes a
  constant-true bypass. The E128146, E128266, and E128172 fixes reuse that
  delete-the-bypass shape.

## Promotions

| ID | Rule | Rewrite | Gate work | Risk |
| -- | ---- | ------- | --------- | ---- |
| E128215 | StringBuilder without capacity | Capacity argument from `LoopCount.TryGetCount` | Decision record only | Negligible |
| E128172 | Broad empty catch around `Assert` | Unwrap the try/catch | None, analyzer gates the shape | Low |
| E128146 | Constant-true weak TLS switch | Delete the `SetSwitch` statement | None | Accepted E128156 class |
| E128149 | `AesGcm` tag size below 16 | Constant becomes 16 | None, unique compliant value | Peer tag size changes |
| E128266 | `X509VerificationFlags` weakening | `NoFlags` or delete the `\|=` | None | Weakened checks then fail |
| E128176 | Event subscription, no unsubscribe | Append `-=` to each dispose method | None, analyzer proves zero removals | Low, idempotent |
| E128207 | `Type.GetX` in a loop | Hoist to a local | Fixer-side reassignment scan | Exception timing moves |
| E128210 | `new Regex` in a loop | Hoist to a local | Fixer-side reassignment scan | Exception timing moves |
| E128190 | `FileStream` without async I/O | Flip `useAsync` or or-in the flag | Analyzer awaited-call scan | Low once gated |
| E128250 | Dead field store | Delete the assignment | Analyzer property and indexer exclusion | Low |
| E128227 | HTTP body read, no size bound | Insert `LoadIntoBufferAsync(cap)` | New cap option | Oversized body throws |
| E128267 | Decompression, no output bound | Total variable plus throw past cap | New cap option | Structured insertion |
| E128208 | ConcurrentDictionary double lookup | `TryGetValue` with an out local | Analyzer write decline, no fix-all | Low with declines |
| E128226 | Comparer set built by a loop | Collection expression fill | Single-`Add`-body proof, C# 12 gate | Low with declines |
| E128179 | Options bound, no validation | Append the validate calls | Attributes-present check | Startup fail-fast |
| E128142 | Managed or CNG direct instantiation | Factory swap from `SuggestFactory` | Helper hoist, report/fix alignment | Low with declines |
| E128068 | Sort operation inside a loop | Hoist before the loop | Receiver-unchanged scan | Medium, cut line |

## Defers and Reversals

- E128162 moved to declined. Reordering a read before `Dispose()` is a
  semantic judgment. The analyzer flags members that are legal after dispose,
  such as `MemoryStream.ToArray()`, so the fixer cannot tell broken code from
  working code.
- E128193 moved to declined. The alias-escape proof needs whole-member
  dataflow. The inserted `Dispose()` call is side-effectful, and an
  `IAsyncDisposable` field needs an awaited form the loop may not allow.
- E128200 became the one conditional candidate. A local-only `delegate*` to
  `Func` swap is mechanical, but the rule must first prove the pointer never
  reaches native code, because a delegate at a native boundary recreates the
  E128128 collection hazard.

## Notable Keeps

- E128145: raising the PBKDF2 count breaks previously derived keys.
- E128228: flipping a token validation flag on without issuer policy bricks
  authentication.
- E128221: the `is`-pattern one-token deletion fails on nullable unions,
  where the null path changes from throw to false branch.
- E128171: a delete-the-placeholder-test fixer was considered and rejected.
  A committed `Assert.Fail` stub can be a live Red-phase artifact, and the
  analyzer cannot distinguish it from an abandoned one.
- E128173: the E128047 justification scaffold does not converge, because the
  diagnostic demands non-blank text the fixer cannot supply.
- E128264: reordering regex branches changes captured group values, and an
  atomic conversion changes the accepted language.
- E128247: un-readonlying a field changes mutation semantics for existing
  callers, and making the struct `readonly` breaks its mutators.

## Discovered Constraints

- The promoted set must match the reported set. Where a fixer fixes a
  subset, the analyzer report narrows to the same subset, as planned for
  E128142.
- The release gate fails a change to analyzer or fixer sources without a
  version bump, so the ship phase bumps once for the batch.
- Collection expressions do not parse below C# 12, so E128226 gates on
  `LanguageVersion`.
- `ArgumentOutOfRangeException.ThrowIfGreaterThan` is the bound shape the
  decompression analyzer already accepts, so the E128267 output is by
  construction in the accepted-good form of the rule.

## Acceptance Criteria

The acceptance contract lives in the tasks file of this plan. The plan gate
blocks plan closure until every contract item is checked.
