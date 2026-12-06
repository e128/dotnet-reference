# IDisposableAnalyzers Port Tasks

*Created: 2026-12-06T15:56:11Z*

## Phase 1: Local Syntax Rules

- [x] Inventory the 26 rules and the consumer suppressions.
- [x] Record the skip decision and the narrow shapes.
- [x] Scaffold E128290 `Task is returned from a using scope`.
- [x] Write the E128290 tests. Include the awaited return and the unrelated
      task receiver as silent cases.
- [x] Implement E128290. Include `using`, `using var`, and `await using`.
- [x] Scaffold E128291 `Reference type used in finalizer context`.
- [x] Write the E128291 tests. Include the value-type and P/Invoke silent cases.
- [x] Implement E128291 for the finalizer and the non-disposing branch.
- [x] Run `scripts/test.sh` for both test classes and `scripts/check.sh`.

## Phase 2: Local Ownership Rules

- [x] Port E128289 `Disposed instance is returned`.
      Exclude a return inside a nested lambda or local function.
- [x] Port E128288 `Injected disposable is disposed`.
      Exclude a field assigned from a parameter.
- [x] Verify the narrow shapes clear the IDISP007 and IDISP011 sites.
      All eleven consumer suppressions dispose a field or property, or return
      from an arrow-bodied local function.
- [x] Run the targeted tests and `scripts/check.sh`.

## Phase 3: Creation Rules

- [x] Port E128286 `Created disposable is never disposed`.
      Apply the ownership-transfer exclusions.
- [x] Port E128287 `Created disposable is discarded`.
      Exclude a creation nested in an argument.
- [x] Verify the narrow shapes against the consumer sites.
      Ten IDISP001 sites clear. All three IDISP004 sites clear. The
      `Terminal.Initialize()` call assigns to a discard.
- [x] Run the targeted tests and `scripts/check.sh`.

## Phase 4: Parity And Divergence

- [x] Fill the parity matrix for E128286 to E128291.
- [x] Record the divergences in
      `lode/decisions/analyzer-package-ports.md` and
      `lode/dotnet/analyzers/rule-details-package-ports.md`.
- [x] Update the README rows, release tracking, and rule counts.

## Phase 5: Release And Migration

- [x] Bump E128.Analyzers to 3.17.1.
- [x] Merge consumer pull request 815 to remove IDisposableAnalyzers.
- [x] Remove every IDISP suppression. Add one E128288 suppression for the
      view model's transient watcher.
- [x] Run the consumer build and the consumer gate.
- [x] Update the consumer active-stack page and this plan.
- [x] Remove IDisposableAnalyzers from this repository.
