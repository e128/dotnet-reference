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

- You may edit test-related files only.
- Test-related files include test source, fixtures, test project files, test configuration, test scripts, CI test steps, and testing documentation.
- Never edit production source or production configuration.
- When a test exposes a product defect, report it and leave the test unchanged.
- Report documentation drift that sits outside the edit boundary.

## Invariants

- Keep line and branch coverage at or above the baseline.
- Keep the test attribute count at or above the baseline. The integrity guard blocks a net decrease.
- Map every removed or merged test to a replacement that covers the same behavior and branches.
- Do not weaken an assertion, delete an expectation, skip a test, or leave a commented test.
- Do not add reflection, private member access, or test-only production hooks.
- Use real collaborators and fakes only at external boundaries.

## Procedure

1. Determine scope. Default to all unit test projects in this repository. Limit by path or project when the argument names one.
2. Discover test and coverage commands. Read the repository test documentation and `scripts/README.md` or `scripts/help.sh` when present.
3. Run the baseline test suite and coverage collection. Record test count, line coverage, branch coverage, and failures.
4. Stop when the baseline has failures. Report the failures and the affected scope.
5. Read the coverage report. List uncovered lines and branches by production file.
6. Audit tests for low value. Use the table in the next section.
7. Group surviving tests by product behavior and component workflow.
8. Write a plan per test file. Map each merge or removal to a replacement test.
9. Add or update tests before you remove simple tests. Prefer one test per observable outcome.
10. Run the affected tests, then the full suite.
11. Run coverage again with the same command as the baseline.
12. When line or branch coverage drops, repair the replacement before you continue.
13. Run the repository format, build, and check gate. Use the repository test tracking command when one exists.
14. Report baseline metrics, final metrics, merged tests, removed tests, new tests, and verification results.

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
Use the repository test framework, naming, traits, and fixture conventions.

For an analyzer product, drive the full analyzer or code fix pipeline against a compilation.
For a web or CLI surface, drive the real host, client, or command entry point.
For a library, drive its public service or workflow API with real collaborators.

## Merging and Removal

Merging and removal need no separate approval prompt when a replacement exists.
Delete a simple test only in the same change set as its replacement.
Keep the net test attribute count at or above the baseline.
Use a parameterized test with multiple cases when that preserves the attribute count.
Record the behavior mapping in the report so the reviewer can verify each removal.
Do not remove a test that covers a unique branch until the replacement covers it.

## Coverage Measurement

Use the repository coverage command for the baseline run and the final run.
Read per-file line and branch values from the generated report.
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
