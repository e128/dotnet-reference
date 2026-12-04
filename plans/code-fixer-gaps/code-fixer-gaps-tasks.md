# Code Fixer Gap Tasks
*Updated: 2026-12-04T04:14:07Z*

## Phase 0: Durable no-fix records

- [x] Write no-fix rationale entries to `lode/decisions/code-fixers-design.md` for E128045, E128046, E128167, E128169, E128172, E128173, E128174, E128179, E128218, E128232, E128236, E128237, E128257, E128259, E128262
- [x] Write no-fix rationale entries to `lode/decisions/code-fixers-other.md` for the eleven Unsafe rules: E128125, E128126, E128127, E128128, E128129, E128136, E128137, E128138, E128200, E128254, E128261
- [x] Write no-fix rationale entries to `lode/decisions/code-fixers-reliability.md` for its 40 declined rules and the 2 conditional candidates E128162 and E128193
- [x] Write no-fix rationale entries to `lode/decisions/code-fixers-performance.md` for its 22 declined rules and the 5 conditional candidates
- [x] Write no-fix rationale entries to `lode/decisions/code-fixers-security.md` for its 19 declined rules and the 3 conditional candidates
- [x] Record the 11 conditional candidates with their gate conditions, and check the reason for each against the audit table
- [x] Run `scripts/lode-check.sh` on every edited file

## Phase 1: Security fixers

- [x] Write the failing tests in `tests/E128.Analyzers.Tests/` for E128156: accepting-callback assignment and `SslStream` argument, plus decline cases
- [x] Add `src/E128.Analyzers.CodeFixers/Security/CertificateValidationBypassCodeFixProvider.cs` for E128156
- [x] Write the failing tests for E128147: parameterless constructor and typed-declaration decline cases
- [x] Add `src/E128.Analyzers.CodeFixers/Security/RngServiceProviderCodeFixProvider.cs` for E128147
- [x] Write the failing tests for E128150: the four name mappings, plus `Shake` and `Kmac` declines
- [x] Add `src/E128.Analyzers.CodeFixers/Security/Sha3FamilyCodeFixProvider.cs` for E128150
- [x] Record each fixer rationale in `lode/decisions/code-fixers-security.md`
- [x] Update the three README rule sections and the fixer tables
- [x] Run `scripts/check.sh`

## Phase 2: Reliability release fixers

- [x] Extract one shared internal wrap helper in `src/E128.Analyzers.CodeFixers/Reliability/` for the try/finally shape, with the E128057 gate conditions and the `goto` decline
- [x] Write the failing tests for E128270: wrap, zero-and-Return in finally, and decline cases
- [x] Add `src/E128.Analyzers.CodeFixers/Reliability/PooledBufferReturnCodeFixProvider.cs` for E128270, gated on `CryptographicOperations` in the consumer compilation
- [x] Write the failing tests for E128175: `Wait` and `WaitAsync` wraps, plus the timeout-overload decline
- [x] Add `src/E128.Analyzers.CodeFixers/Reliability/SemaphoreReleaseCodeFixProvider.cs` for E128175
- [x] Write the failing tests for E128189: wrap and decline cases
- [x] Add `src/E128.Analyzers.CodeFixers/Reliability/GcHandleFreeCodeFixProvider.cs` for E128189
- [x] Record each fixer rationale in `lode/decisions/code-fixers-reliability.md`
- [x] Flip the three README "No code fix" lines and update the fixer tables
- [x] Run `scripts/check.sh`

## Phase 3: Performance fixer

- [x] Write the failing tests for E128212: foreach source and element-access receiver, plus a compile-decline case for neither shape
- [x] Add `src/E128.Analyzers.CodeFixers/Performance/ToCharArrayCodeFixProvider.cs` for E128212
- [x] Record the rationale in `lode/decisions/code-fixers-performance.md`
- [x] Replace the README decline and update the fixer table
- [x] Run `scripts/check.sh`

## Phase 4: Version bump and ship

- [x] Bump `<Version>` with `scripts/internal/version-bump.sh`
- [x] Verify the release gate with `scripts/internal/analyzer-release-check.sh --base <previous-main-commit>`
- [x] Verify the README audit with `scripts/internal/readme-audit.sh`
- [x] Run `scripts/readme-table-diff.sh --analyzer`

## Acceptance Contract

- [x] Every new fixer class inherits `E128CodeFixProviderBase` and validates each precondition before `RegisterCodeFix`
- [x] Every new fixer test class runs through `CodeFixTestRunner` and carries `[Trait("Category", "CI")]`
- [x] Every README rule section with a new fixer drops its "No code fix" statement and shows the fixer
- [x] `lode/decisions/` carries a rationale entry for every rule touched by this plan
- [x] The 110 declined rules carry a durable rationale in `lode/decisions/`
- [x] One version bump covers the batch, and the release gate passes against the previous main commit
- [x] `scripts/check.sh` passes after the final edit of each phase
