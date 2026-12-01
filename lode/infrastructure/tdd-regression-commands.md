# TDD Regression Commands
*Updated: 2026-12-01T12:16:11Z*

The commands and the LLM workflow for `scripts/tdd-track.sh`. The method, schema, and invariants live in [TDD Regression Tracking](tdd-regression-tracking.md).

## Commands

Register a new LLM test file before the Red run:

```bash
scripts/tdd-track.sh register --changed --origin llm-generated
```

Register one test case, or approve a baseline:

```bash
scripts/tdd-track.sh register --test "tests/Example.Tests/PriceTests.cs::Example.Tests.PriceTests.Rounds_Up"
scripts/tdd-track.sh register --file tests/Example.Tests/PriceTests.cs --approve
```

Run tests and attribute every failure:

```bash
scripts/tdd-track.sh analyze -- GreeterTests
scripts/tdd-track.sh analyze -- --trait Category=CI
```

Run one full analysis after the feature lands. It adopts every observed test and
records the first baseline:

```bash
scripts/tdd-track.sh analyze -- --all
```

Analyze an existing report without a test run:

```bash
scripts/tdd-track.sh analyze --no-run --trx .tdd/tmp/trx-2026-11-19T20-37-01Z --json
```

Resolve an open event by hand after a test rename. The test never passes again
under the old name, so `analyze` cannot close the event. `close` requires a
reason. It fails when no open event, or more than one, matches the key:

```bash
scripts/tdd-track.sh close --test "Fix_OldName" --reason "renamed to Fix_NewName"
```

Print prompt-ready history for the files in the working tree:

```bash
scripts/tdd-track.sh report --markdown
scripts/tdd-track.sh report --markdown --files "src/Example/Price.cs"
```

`analyze` exits 1 when a test fails and 2 when no TRX exists. `--dry-run`
prints the classification and writes no tracked file.

## LLM Workflow

1. Write the failing test.
2. Tag the new test: `scripts/tdd-track.sh register --changed --origin llm-generated`.
3. Run `scripts/tdd-track.sh analyze -- <ClassName>`.
4. Confirm the failure is `unverified_red`, not a harness error.
5. Implement the production code and run `analyze` again.
6. Treat a new `unverified_red` that fails identically twice as a suspect test.
7. After a production change, treat a `confirmed_regression` on a verified test
   as a real break and fix the production code, not the assertion.
8. Add the `report --markdown` block to the next prompt when it is not empty.

## Related

- [TDD Regression Tracking](tdd-regression-tracking.md): data files, schema, classification, and invariants.
- [Testing](../dotnet/testing.md): MTP, xUnit v3, categories, and test scripts.
