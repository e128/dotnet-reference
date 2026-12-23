# TDD Regression Tracking
*Updated: 2026-12-11T03:55:27Z*

`scripts/tdd-track.sh` separates real regressions from Red-phase failures in
the Red/Green TDD loop with coding LLMs. It records the provenance of every
test, classifies each failure, and keeps an append-only regression ledger.

The test runner is Microsoft Testing Platform (MTP) with xUnit v3. MTP writes
TRX through `Microsoft.Testing.Extensions.TrxReport`. Every test project
references that package. `scripts/test.sh --trx-dir DIR` collects the reports
for one run. See [Testing](../dotnet/testing.md) for the runner contract.

## Data Files

| Path                              | Tracked | Content                                         |
| --------------------------------- | ------- | ----------------------------------------------- |
| `.tdd/test-registry.json`         | Yes     | Test file and test case provenance and baseline |
| `.tdd/regression-catches.jsonl`   | Yes     | Append-only `caught` and `resolved` events      |
| `.tdd/state.json`                 | No      | Open events, iteration counts, last run         |
| `.tdd/tmp/`                       | No      | Parsed results, TRX input, last test output     |

The registry and the ledger are the shared record. The runtime state rebuilds
from the ledger, so a lost state file does not lose an open event.

## Registry Schema

The key of a test entry is `test_file::test_name`. The display name includes
theory parameters, so each case has its own baseline.

```json
{
  "schema_version": 1,
  "files": {
    "tests/Example.Tests/PriceTests.cs": {
      "origin": "llm-generated",
      "verified_baseline": false,
      "registered_at": "2026-11-19T20:37:01Z",
      "registered_commit": "<sha>"
    }
  },
  "tests": {
    "tests/Example.Tests/PriceTests.cs::Example.Tests.PriceTests.Rounds_Up": {
      "test_file": "tests/Example.Tests/PriceTests.cs",
      "test_name": "Example.Tests.PriceTests.Rounds_Up",
      "method_name": "Rounds_Up",
      "class_name": "Example.Tests.PriceTests",
      "origin": "llm-generated",
      "verified_baseline": true,
      "first_green_commit": "<sha>",
      "first_green_at": "2026-11-19T20:37:01Z"
    }
  }
}
```

`origin` is `llm-generated` or `human-written`. A test entry inherits the file
origin when it has none. `verified_baseline` becomes true on the first passing
run, and `first_green_commit` records that commit. `register --approve` marks a
file or case as a baseline without a passing run. Git hooks are not installed
in this repository, so `analyze` is the post-test command.

## Classification Order

The classifier reads the TRX result, the registry, and the changed files.
The order is fixed, and the first match wins.

The classifier is a C# file-based app in `tools/tdd-track`. `scripts/tdd-track.sh`
calls it for `classify` and `analyze`. Run `dotnet run tools/tdd-track/Program.cs
-- self-test` for the property cases over the branch table and the failure-kind
signatures.

```mermaid
flowchart TD
    A[Test result] --> B{Outcome failed?}
    B -->|No| C[passed]
    B -->|Yes| D{Environment signature?}
    D -->|Yes| E[harness_or_env_error]
    D -->|No| G{Baseline verified?}
    G -->|No| H[unverified_red]
    G -->|Yes| F{Test files changed and no production file?}
    F -->|Yes| E
    F -->|No| I{Production file changed?}
    I -->|No| E
    I -->|Yes| J[confirmed_regression]
```

- `assertion`: XUnit assertion text such as `Assert.Equal() Failure` or
  `Xunit.Sdk.*Exception`. Assertion detection runs first.
- `environment`: timeout, cancellation, network, missing assembly, mock,
  fixture, or compilation text. The pattern list lives in `CLASSIFY_JQ`.
- `behavior`: every other exception. A production exception counts as a
  behavior failure.

`harness_or_env_error` covers test-only edits and a verified failure with no
production change. A test-only edit means changed test files and no changed
production file. A flaky verified test without a production change also lands
here. An unverified failure stays `unverified_red` when its test file is new.
That case is the normal Red phase.

Changed files come from `HEAD~1..HEAD`, the staged tree, the working tree, and
untracked files. A production file is a path under `src/` or `benchmarks/`.
A test file is a path under `tests/` or a file whose name ends in `Tests.cs`.

## Event Lifecycle

```mermaid
stateDiagram-v2
    [*] --> Passing
    Passing --> Caught: verified baseline, production change, behavior failure
    Caught --> Caught: same failure repeats, iterations increase
    Caught --> Resolved: the test passes, or close resolves it by hand
    Resolved --> Caught: a later change breaks it again
```

A `caught` event is appended only when no open event exists for the test. A
repeat failure increments `iterations` in the state and appends nothing. The
open set is rebuilt from the ledger on every run, so re-running the same suite
cannot spam the ledger. A pass closes the open event and appends `resolved`
with `iterations_to_green` and `fix_commit`. `iterations_to_green` counts the
failing analysis runs that observed the event before the passing run.

Each ledger line has this shape:

```json
{"event_id":"<uuid>","timestamp":"2026-11-19T20:37:01Z","event_type":"caught",
 "base_commit":"<sha>","current_commit":"<sha>",
 "test_file":"tests/Example.Tests/PriceTests.cs",
 "test_name":"Example.Tests.PriceTests.Rounds_Up","test_origin":"llm-generated",
 "changed_prod_files":["src/Example/Price.cs"],
 "failure_summary":{"kind":"assertion","message":"Assert.Equal() Failure: Values differ"},
 "resolution_details":null}
```

A `resolved` event carries `resolution_details` with `caught_event_id`,
`fix_commit`, `iterations_to_green`, and the production files changed at
resolution. A manual close writes `closed_manually: true`, the `reason`, and a
null `fix_commit` and `iterations_to_green`. The report average skips a null
`iterations_to_green`, and the report counts manual closes apart.

## Commands

The commands (`register`, `analyze`, `close`, `report`) and the LLM workflow live in [TDD Regression Commands](tdd-regression-commands.md).

## Monitoring

Five surfaces read the same files.

- `scripts/tdd-track.sh report` prints totals, the origin split, hotspot files,
  and the mean iterations to green.
- `scripts/tdd-track.sh report --markdown` prints the past regressions that
  touch the working tree. Add it to a prompt.
- `scripts/tdd-track.sh analyze ... --markdown` prints the current-run counts
  and the confirmed regressions.
- `.claude/statusline.sh` shows the open event count from `.tdd/state.json`.
- The CI `Report: TDD regressions` step writes the current-run summary and the
  historical markdown to the GitHub job summary. It adds a warning annotation
  for each confirmed regression. The step runs only when the job has a failing
  step, so a green run prints nothing.

CI analyzes with `--dry-run`, so a runner never rewrites the tracked files. The
registry must be populated and committed from a local run. Do this once:

```bash
scripts/tdd-track.sh analyze -- --all
git add .tdd/test-registry.json
```

The CI checkout uses `fetch-depth: 2`. `HEAD~1` gives the previous commit on
`main`. `dotnet test` writes the TRX files and
the analysis JSON under `test-results/`, which the existing coverage artifact
uploads.

## Invariants

- `dotnet test` owns `--results-directory`. A test app accepts one value.
  `scripts/test.sh` passes `--report-trx` after `--` and the directory before it.
- The merged TRX under `merged/` is skipped. Reading it would count every test
  twice.
- The registry update writes an atomic temporary file and renames it.
- The ledger is append-only. Never rewrite a line.
- `analyze` and `close` hold the lock directory `.tdd/ledger.lock` and record the
  owner PID in `pid`. A second writer fails at once. A writer reclaims the lock
  when the recorded PID is gone, so a killed run does not block later runs.
- `report` derives the open set from the ledger. `analyze` drops a state entry
  that the ledger resolved, so a stale `.tdd/state.json` heals itself.
- The classifier resolves a test file from the TRX class name through the
  `tests/` file index. A class name that does not match a file falls back to a
  method search.
- `--origin` applies to newly observed tests and files. It never retags an
  existing entry. Use `register` to retag.

## Test Suite

`scripts/tdd-track-test.sh` runs the classifier, parser, registry, dedupe,
resolution, and report behavior in throwaway git repositories with synthetic
TRX. It runs in the CI `lint` job. Run it directly after a script change.

## Related

- [Testing](../dotnet/testing.md): MTP, xUnit v3, categories, and test scripts.
- [Shell Authoring](shell-authoring.md): script prerequisites and the lint gate.
- [Script Catalog](../../scripts/README.md): the script list.
