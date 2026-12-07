# Analyzer Candidates Batch 2 Tasks

*Created: 2026-12-06T22:43:00Z*

## Phase 1: Register And Await Helper

- [x] Mark the 16 register rows `planned`.
- [x] Move `ParenthesizeAwaitIfReceiver` into `FixSyntax`.
- [x] Route the four fixers through the moved helper.
- [x] Add `AwaitExpressionConstructionTests` and confirm it fails on a stray
      `SyntaxFactory.AwaitExpression` call.
- [x] Run `scripts/test.sh` for the affected fixer tests.

## Phase 2: Narrow E128280 And E128076

- [x] Add `AssertionDelegates` and exempt `ThrowsAsync` family arguments in
      E128280.
- [x] Extract `TaskDelegateConversions` from E128280.
- [x] Add `AngleSharpCollections` and narrow E128076 to live collections.
- [x] Update the E128076 descriptor, fixer text, and synthetic stubs.
- [x] Run E128280 and E128076 tests.

## Phase 3: E128297 And E128292

- [x] Add E128297 `CommandActionDiscardsExitCodeAnalyzer` and tests.
- [x] Add the E128297 fix for the `_ = await` and bare-await shapes.
- [x] Exempt a lambda passed to `Command.SetAction` in E128280.
- [x] Add E128292 `GuardPredicateReturnsTrueAnalyzer` and tests.
- [x] Run the E128297, E128292, and E128280 tests.

## Phase 4: E128165 And E128296

- [x] Widen E128165 with `PostQuantumImportSinks` and add tests.
- [x] Add E128296 `StaticIvOrNonceAnalyzer` and tests.
- [x] Extract `ConstantSources` from the two consumers.
- [x] Test E128165 with a netstandard2.0 reference set and no PQC type.
- [x] Run the E128165 and E128296 tests.

## Phase 5: E128293, E128294, E128295

- [x] Add E128293 `RuntimeTypeActivationAnalyzer` and tests.
- [x] Add `GrpcTypes` and E128294 `GrpcDetailedErrorsAnalyzer` with tests.
- [x] Add E128295 `GrpcCallCredentialsOverPlaintextAnalyzer` with tests.
- [x] Run the three test classes.

## Phase 6: E128218 Scaffold Fix

- [x] Add `members` and `kind` to the E128218 diagnostic properties.
- [x] Add the enum and transition scaffold fix.
- [x] Add accept and decline fix tests.
- [x] Amend `lode/decisions/code-fixers-design.md`.
- [x] Run the E128218 analyzer and fix tests.

## Phase 7: DI Architecture Test

- [x] Extract `AddReferenceWebServices` from `Program.cs`.
- [x] Add `DependencyInjectionTests` with `ValidateOnBuild` and
      `ValidateScopes`.
- [x] Resolve every closed descriptor and skip open generics.
- [x] Confirm the test fails against a temporary non-public constructor.
- [x] Run the architecture test class.

## Phase 8: consumer Threshold

- [x] Create a consumer branch for the threshold change.
- [x] Remove the `MaxTextLength` default from `TextRemovalRule`.
- [x] State a threshold at every call site, including named-argument sites.
- [x] Run the Harvest tests and the consumer gate.
- [x] Record the site count and the threshold choices.

## Phase 9: Probe, Register, Release

- [ ] Probe the new and changed rules over consumer and record the counts.
- [x] Move shipped rows to `catalog.md`, add changed rows, and delete detail
      sections.
- [x] Add the S6585 and CA1508 skips to `skipped-decisions.md`.
- [x] Add the E128298 row to `skipped-decisions.md` if the probe fails it.
- [x] Update the README tables and rule sections.
- [x] Update the rule-details pages and decision records.
- [x] Run `scripts/rule-count.sh --write`.
- [x] Run `scripts/internal/version-bump.sh E128.Analyzers minor`.
- [x] Run `scripts/internal/analyzer-promote.sh`.
- [x] Run `scripts/check.sh` and `scripts/lode-check.sh --changed`.

## Acceptance Contract

- [x] `scripts/check.sh` passes.
- [x] Every new rule has a descriptor, tests, a README row, and a release row.
- [x] The E128218 fix has an accept test and a decline test.
- [x] The DI test builds the real registration with `ValidateOnBuild`.
- [x] The await-receiver source-shape test fails on a call outside the helper.
- [x] All 16 register rows are resolved.
