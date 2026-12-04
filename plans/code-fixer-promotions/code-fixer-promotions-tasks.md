# Code Fixer Promotions Tasks
*Updated: 2026-12-04T15:02:25Z*

## Phase 0: Verdict records

- [x] Move E128162 and E128193 to the declined entries in `lode/decisions/code-fixers-reliability.md` with the review reasons
- [x] Add the E128221 near-miss note to `lode/decisions/code-fixers-reliability.md`
- [x] Add E128200 to the roadmap conditional list with its native-escape gate
- [x] Run `scripts/lode-check.sh` on every edited file

## Phase 1: One-node rewrites and deletions

- [x] Write the failing tests for E128215: the capacity rewrite and the non-pure-chain decline
- [x] Add `src/E128.Analyzers.CodeFixers/Performance/StringBuilderCapacityCodeFixProvider.cs` for E128215
- [x] Write the failing tests for E128172: the unwrap rewrite, the comment-bearing catch decline, and the fix-all case
- [x] Add `src/E128.Analyzers.CodeFixers/Testing/SwallowedAssertionCodeFixProvider.cs` for E128172
- [x] Write the failing tests for E128146: both constant-true switch shapes, plus the literal and cast declines
- [x] Add `src/E128.Analyzers.CodeFixers/Security/WeakTlsSwitchCodeFixProvider.cs` for E128146
- [x] Write the failing tests for E128149: the constructor rewrite, the literal-buffer extension, and the computed-size decline
- [x] Add `src/E128.Analyzers.CodeFixers/Security/AesGcmTagSizeCodeFixProvider.cs` for E128149
- [x] Write the failing tests for E128266: the assignment rewrite, the `\|=` deletion, and the `RevocationMode.NoCheck` decline
- [x] Add `src/E128.Analyzers.CodeFixers/Security/ChainVerificationFlagsCodeFixProvider.cs` for E128266
- [x] Write the failing tests for E128176: the dispose-append rewrite, the lambda-handler decline, and the idempotency case
- [x] Add `src/E128.Analyzers.CodeFixers/Reliability/EventUnsubscribeCodeFixProvider.cs` for E128176
- [x] Record each fixer rationale in the matching `lode/decisions/code-fixers-<category>.md` file
- [x] Flip the six README "No code fix" lines and update the fixer tables
- [x] Run `scripts/check.sh`

## Phase 2: Hoists, flips, and a dead-store deletion

- [x] Extract one shared internal hoist helper in `src/E128.Analyzers.CodeFixers/Performance/` shaped like `ReadonlyFieldLoopHoistCodeFixProvider`
- [x] Write the failing tests for E128207: the hoist rewrite, the reassignment decline, and the unique-name case
- [x] Add `src/E128.Analyzers.CodeFixers/Performance/ReflectionLookupHoistCodeFixProvider.cs` for E128207
- [x] Write the failing tests for E128210: the hoist rewrite and the reassignment decline
- [x] Add `src/E128.Analyzers.CodeFixers/Performance/RegexInstanceHoistCodeFixProvider.cs` for E128210
- [x] Write the failing tests for E128190: the `useAsync` flip, the options or-in, and the no-async-consumption decline
- [x] Add the awaited-call scan to `Performance/FileStreamWithoutUseAsyncAnalyzer.cs` and `src/E128.Analyzers.CodeFixers/Performance/FileStreamUseAsyncCodeFixProvider.cs` for E128190
- [x] Write the failing tests for E128250: the deletion rewrite and the property-read decline
- [x] Strengthen the side-effect test in `Reliability/DeadFieldStoreAnalyzer.cs` and add `src/E128.Analyzers.CodeFixers/Reliability/DeadFieldStoreCodeFixProvider.cs` for E128250
- [x] Record each fixer rationale in the matching `lode/decisions/` file
- [x] Flip the four README "No code fix" lines and update the fixer tables
- [x] Run `scripts/check.sh`

## Phase 3: Bounded-body guards

- [x] Add the cap option surface for E128227 and E128267, following `PoolRentCapacityGuardCodeFixProvider`
- [x] Write the failing tests for E128227: the insertion rewrite and the awaitable, receiver, initializer, and existing-guard declines
- [x] Add `src/E128.Analyzers.CodeFixers/Security/HttpBodyBoundCodeFixProvider.cs` for E128227
- [x] Write the failing tests for E128267: the total-plus-throw rewrite and the `CopyTo` and non-identifier-count declines
- [x] Add `src/E128.Analyzers.CodeFixers/Security/DecompressionBoundCodeFixProvider.cs` for E128267
- [x] Record each fixer rationale in `lode/decisions/code-fixers-security.md`
- [x] Flip the two README "No code fix" lines and update the fixer tables
- [x] Run `scripts/check.sh`

## Phase 4: Proof-gated rewrites

- [x] Add the map-write decline to `Performance/ConcurrentDictionaryDoubleLookupAnalyzer.cs`
- [x] Write the failing tests for E128208: the `TryGetValue` rewrite, the write and lambda declines, and the no-fix-all case
- [x] Add `src/E128.Analyzers.CodeFixers/Performance/ConcurrentDictionaryTryGetValueCodeFixProvider.cs` for E128208
- [x] Write the failing tests for E128226: the collection-expression rewrite, the multi-loop and lambda declines, and the language-version decline
- [x] Add `src/E128.Analyzers.CodeFixers/Performance/ComparerSetCollectionCodeFixProvider.cs` for E128226
- [x] Add the attributes-present check to `Design/OptionsValidationMissingAnalyzer.cs`
- [x] Write the failing tests for E128179: the validate-call rewrite, the no-attributes decline, and the missing-package decline
- [x] Add `src/E128.Analyzers.CodeFixers/Design/OptionsValidationCodeFixProvider.cs` for E128179
- [x] Hoist `SuggestFactory` into an internal structured helper and narrow the report set in `Security/FipsDirectInstantiationAnalyzer.cs`
- [x] Write the failing tests for E128142: the factory swap and the typed-declaration, field, and pass-through declines
- [x] Add `src/E128.Analyzers.CodeFixers/Security/CryptoFactoryCodeFixProvider.cs` for E128142
- [x] Record each fixer rationale in the matching `lode/decisions/` file
- [x] Flip the four README "No code fix" lines and update the fixer tables
- [x] Run `scripts/check.sh`

## Phase 5: Sort hoist (cut line)

- [x] Write the receiver-unchanged scan design before any code
- [x] Write the failing tests for E128068: the hoist rewrite and the receiver-mutation, property, and LINQ declines
- [x] Add `src/E128.Analyzers.CodeFixers/Performance/SortHoistCodeFixProvider.cs` for E128068
- [x] Record the rationale in `lode/decisions/code-fixers-performance.md`
- [x] Flip the README "No code fix" line and update the fixer tables
- [x] Run `scripts/check.sh`
- [x] If the scan design grows past syntax-level checks, stop and leave the decline recorded

## Phase 6: Version bump and ship

- [x] Bump `<Version>` with `scripts/internal/version-bump.sh`
- [x] Verify the release gate with `scripts/internal/analyzer-release-check.sh`
- [x] Verify the README audit with `scripts/internal/readme-audit.sh`
- [x] Run `scripts/readme-table-diff.sh --analyzer`

## Acceptance Contract

- [x] Every new fixer class inherits `E128CodeFixProviderBase` and validates each precondition before `RegisterCodeFix`
- [x] Every new fixer test class runs through `CodeFixTestRunner` and carries `[Trait("Category", "CI")]`
- [x] Every README rule section with a new fixer drops its "No code fix" statement and shows the fixer
- [x] The promoted set matches the reported set for every rule whose analyzer report narrows
- [x] `lode/decisions/` carries a rationale entry for every rule this plan touches
- [x] The roadmap conditional list names only E128200 with its native-escape gate
- [x] One version bump covers the batch, and the release gate passes
- [x] `scripts/check.sh` passes after the final edit of each phase
