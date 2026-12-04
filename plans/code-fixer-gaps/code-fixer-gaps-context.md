# Code Fixer Gap Context
*Updated: 2026-12-03T22:51:22Z*

## Problem

136 of 264 rules ship with a code fixer. The remaining 128 rules report a
diagnostic with no code action. Some declines are correct, because the remedy
is a policy or domain decision. Others are conservative README statements that
a mechanical rewrite can replace. This plan records the verdict of a full
review and covers the rules a safe fixer can add.

## Audit Method

Five parallel audits covered the categories Unsafe, Security, Reliability with
Maintainability and root helpers, Performance, and Design with Style, Testing,
and FileSystem. Each audit read the rule section in
`src/E128.Analyzers/README.md`, the analyzer source, and the shipped fixers,
then gave one verdict per rule: FIX, MAYBE, or NO-FIX.

Three resolution traps shaped the ID set:

- Fixers reference diagnostic IDs through named constants, such as
  `GeneratedRegexAnalyzer.TimeoutDiagnosticId`, so a literal string search
  misses E128011 through E128014.
- `SortInLoopAnalyzer.cs` declares three diagnostic IDs, E128068, E128069,
  and E128153, so an ID-per-file count undercounts.
- E128220 lives in the separate `src/E128.Analyzers.Union/` project, and a
  provider under `CodeFixers/Testing/` fixes E128107.

## Verdict Summary

| Verdict | Count | Disposition |
| ------- | ----- | ----------- |
| FIX | 7 | This plan builds each fixer |
| MAYBE | 11 | Deferred to the roadmap, each needs one gate |
| NO-FIX | 110 | Phase 0 records the durable rationale |

## New Fixers

| ID | Rule | Rewrite | Risk |
| -- | ---- | ------- | ---- |
| E128156 | Cert validation accepts every cert | Delete the callback assignment or the `SslStream` argument | Self-signed dev setups fail on the next request, by design |
| E128147 | Deprecated RNG type | `RandomNumberGenerator.Create()` swap | None at call sites, the type adds no members beyond its base |
| E128150 | SHA-3 family | Name map to SHA-2 counterparts | Digest values change, the accepted E128071 risk |
| E128270 | Rented buffer never returned | try/finally with zero and `Return` | Zeroing call gated on netstandard2.1 consumers |
| E128175 | Semaphore wait, no finally release | try/finally with `Release` | Decline a `goto` that crosses the region |
| E128189 | GCHandle with no `Free` | try/finally with `Free` | Same gate as E128175 |
| E128212 | `ToCharArray` for index or iterate | Drop the call | None, both shapes are total over the report |

## Conditional Candidates

| ID | Rule | Gate |
| -- | ---- | ---- |
| E128208 | ConcurrentDictionary double lookup | Side-effect-free key, no key writes in the true body, no fix-all |
| E128215 | StringBuilder without capacity | A decision record that accepts a lower-bound estimate |
| E128142 | Managed or CNG direct instantiation | No flow into a concretely typed declaration |
| E128227 | HTTP body read without size bound | A default cap constant |
| E128267 | Decompression without output bound | A default cap constant plus a total-variable introduction |
| E128179 | Options bound with no validation | An existing-validation-attributes check |
| E128162 | Local used after explicit Dispose | Same-block straight-line proof |
| E128193 | Disposable field overwritten in a loop | An alias-escape proof |
| E128068 | Sort operation inside loop | First-statement and receiver-unchanged proof |
| E128190 | FileStream without asynchronous I/O | An async-consumption signal |
| E128226 | Comparer set built by a loop | Single-`Add` body and no escape |

## Confirmed Declines

Each decline below has a one-line reason in the audit tables. Phase 0 copies
those reasons into `lode/decisions/`. The counts per category:

- Unsafe: 11. Every rewrite needs author intent, a native-lifetime proof, or
  a public-signature change. E128125, E128126, E128127, E128128, E128129,
  E128136, E128137, E128138, E128200, E128254, E128261.
- Security: 19. Key sizes, tag sizes, protocol floors, trust policy, config
  values, and KDF choices are peer or deployment decisions. E128143, E128144,
  E128145, E128146, E128148, E128149, E128151, E128164, E128165, E128166,
  E128184, E128191, E128202, E128228, E128241, E128265, E128266, E128268,
  E128272.
- Reliability and root: 40. Failure branches, lifetimes, control-flow
  restructures, and concurrency contracts are design decisions. E128069,
  E128078, E128079, E128089, E128090, E128103, E128111, E128154, E128170,
  E128176, E128177, E128178, E128181, E128182, E128183, E128186, E128188,
  E128192, E128194, E128195, E128196, E128197, E128198, E128199, E128201,
  E128221, E128223, E128234, E128239, E128240, E128243, E128244, E128245,
  E128246, E128248, E128250, E128251, E128258, E128260, E128264.
- Performance: 22. Batch boundaries, policy values, type switches, and
  exception timing are application decisions. E128069, E128106, E128153,
  E128180, E128185, E128187, E128203, E128204, E128206, E128207, E128210,
  E128211, E128213, E128214, E128216, E128217, E128224, E128230, E128247,
  E128249, E128253, E128271. Note E128069 appears in both this list and the
  Reliability list, because `SortInLoopAnalyzer` owns it under Performance and
  the reliability audit derived it through its own bucket. One decision record
  entry covers both.
- Design, Style, and Testing: 18. Naming, ticket numbers, architecture, and
  observable-behavior changes need a human. E128045, E128046, E128104, E128105,
  E128167, E128168, E128169, E128171, E128172, E128173, E128174, E128218,
  E128232, E128236, E128237, E128257, E128259, E128262.

## Discovered Constraints

- A fixer must never offer a rewrite whose value the caller must choose.
  The shipped declines in `lode/decisions/code-fixers-design.md` follow this
  rule, and every new fixer records its own rationale there.
- The release gate fails a change to analyzer or fixer sources without a
  version bump, so Phase 4 bumps once for the batch.
- `CryptographicOperations` is absent before netstandard2.1, so the E128270
  fixer resolves the symbol from the consumer compilation before it emits the
  zeroing call.
- The E128110 zeroing fixer already adds `CryptographicOperations.ZeroMemory`
  before an existing `Return`. The E128270 fixer emits the same pair for the
  missing-return case.
- The house precedent for a mechanical algorithm swap is
  `FipsUnapprovedHashCodeFixProvider` (E128071), which replaces MD5 and SHA1
  with SHA256.
