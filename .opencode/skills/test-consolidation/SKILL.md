---
name: test-consolidation
description: >
  Reorganize tests into behavior-level component integration tests, merge or
  remove redundant simple tests, and raise line and branch coverage. Edits only
  test-related files. Use for test organization, test cleanup, trivial test
  removal, integration test consolidation, and test coverage uplift. Triggers
  on consolidate tests, organize tests, tidy tests, remove simple tests,
  replace unit tests with integration tests, test cleanup, raise branch
  coverage.
argument-hint: "[test path or project] [coverage target]"
allowed-tools: Bash, Read, Edit, Write, Glob, Grep, AskUserQuestion
---

# Test Consolidation

Reorganize existing tests into behavior-level component integration tests.
Remove low-value simple tests only when a replacement covers the same behavior.
Raise line and branch coverage through product behavior.

## Edit Boundary

- Edit only test-related files.
- Test-related files include test source, fixtures, test configuration, test automation, and testing documentation.
- Never edit production source or production configuration.
- When a test exposes a product defect, report it and leave the test unchanged.
- Report documentation drift that sits outside the edit boundary.

## Invariants

- Keep line and branch coverage at or above the baseline.
- Preserve existing test coverage gates. If a gate counts test declarations or cases, keep its count at or above the baseline.
- Map every removed or merged test to a replacement that covers the same behavior and branches.
- Do not weaken an assertion, delete an expectation, skip a test, or leave a commented test.
- Do not add reflection, private member access, or test-only production hooks.
- Use real collaborators and fakes only at external boundaries.

## Procedure

1. Inventory the test suites and their execution groups. If the request names a scope, limit the inventory to that scope.
2. Find the project's test and coverage commands. Identify tests that need external services, tools, or environment setup.
3. Run the baseline tests with coverage. Record the filter, test count, line coverage, branch coverage, and failures.
4. Stop when the baseline has failures. Report the failures and the affected scope.
5. Save the raw baseline outside the report directory. A later run can clear that directory.
6. List uncovered lines and branches by production file. Select gaps that public inputs can reach.
7. For a large suite, propose a pilot with named components before a broad edit.
8. Check how the runner discovers and filters tests. Identify checks that depend on test names, paths, or metadata.
9. Map each old test to its destination. Keep distinct behavior tests and preserve any test tracking history.
10. Add or update replacement tests before you remove simple tests.
11. Run affected tests, then the same suite as the baseline. Use test tracking if the project provides it.
12. Collect final coverage with the same command and filter as the baseline.
13. Compare coverage by production file. Fix each regression before you continue.
14. Run the project's applicable formatting, build, and verification checks.
15. Report baseline metrics, final metrics, test mappings, and verification results.

Separate work by component when delegates edit in parallel. Run tests and coverage from one coordinator after the edits combine.

## Low-Value Test Signals

| Signal | Action |
| --- | --- |
| Test asserts only a constant, default value, or constructor assignment | Merge into a behavior test or remove with replacement |
| Test repeats the same setup and branch with one input change | Convert to a parameterized test or merge into one workflow |
| Test asserts only that no exception occurs | Assert the observable result or side effect |
| Test mirrors one private branch with no product outcome | Replace with a public behavior test |
| Test name describes a coverage gap or code shape | Rename by product behavior during replacement |
| Test covers the same line as a workflow test with no new branch | Remove the duplicate |
| Test needs several mocks to reach one line | Use real collaborators through a higher-level entry point |

## Component Integration Target

A component integration test drives a group of collaborating types through a public entry point.
Use a real implementation for every type that the product owns.
Fake only an external boundary such as a clock, random source, file system, network, or process.
Assert the product outcome at the boundary: returned value, stored state, emitted diagnostic, or output.
Do not assert internal call order or private state.
Use the project's test framework and its conventions for names, metadata, and fixtures.

Start at the interface that callers use, such as a command, an endpoint, or a public API.

## Merging and Removal

Follow local approval rules for test removal.
Delete a simple test only in the same change set as its replacement.
When cases share setup and assertions, use a parameterized test if the framework supports it.
Do not add cases only to meet a count.
Move cases already using the full component pipeline into their existing behavior suite. Keep the assertions and inputs intact.
Record the old and new test identities so the reviewer can verify each move.
Do not remove a test that covers a unique branch until the replacement covers it.

## Coverage Measurement

Use the project's coverage tooling for both runs.
Read per-file line and branch values from the coverage report.
If the tooling cannot report a required metric, report the limit and do not claim that metric held.
Require every measured production file to stay at or above its baseline.
Require total line and branch coverage to rise when gaps were targeted.
Treat a new uncovered branch as a failed replacement.

## Report

Output these items:

- Scope and commands used
- Baseline: test count, line coverage, branch coverage
- Final: test count, line coverage, branch coverage
- Merged or removed tests with replacement mapping
- New integration tests and the behaviors they cover
- Verification results and skipped checks
- Remaining coverage gaps and product defects found
