# Performance Gate
*Updated: 2026-12-30T18:02:34Z*

`scripts/perf-gate.sh` measures the analyzer package consumer path and compares it with a committed baseline. The gate blocks an allocation regression above 1 percent. Time growth warns above 3 percent and twice the run noise.

## Contract

```bash
scripts/perf-gate.sh [--update] [--runner container|host] [--compare-only] [--runs N] \
  [--results DIR] [--baseline FILE] [--json] [--help]
```

The default baseline is `benchmarks/baselines/package-analyzers.json`. `benchmarks/baselines/reference-app.json` records the Core and Web endpoint baseline for comparison. The tool lives in `tools/perf-gate/` and is a C# file-based app. It parses BenchmarkDotNet JSON reports and compares each benchmark by name.

- Allocation above the baseline by more than 1 percent fails the gate.
- Time above the baseline warns only when the runtime id matches the baseline runtime.
- The gate keeps the lowest-allocation sample across the runs. Run-to-run allocation noise in the in-process toolchain makes a single run unreliable.
- The default run count is 3. Each run uses the `--gate` short job in `EntryPoint`.
- The script uses a Podman Linux container by default. The build and benchmark containers each have a limit of four CPUs and 4 GiB. Pass `--runner host` to run on the host. The weekly workflow uses the host runner.
- A missing benchmark in the current run fails the gate. A new benchmark is reported as `newInCurrent`.
- `--update` writes the baseline from the collected results. The timestamp comes from `scripts/ts.sh`.

## Baseline and Workflow

`.github/workflows/perf.yml` runs weekly on `ubuntu-26.04`. Manual dispatch starts the same job. The job runs the host gate and compares the results with the baseline. The baseline records the `linux-x64` runtime of the host runner. A regression fails the job. A meaningful improvement opens a pull request that updates the baseline file.

The workflow treats a row as improved when its allocation change is below the negative allocation threshold or when a new benchmark appears. It writes the comparison summary to the GitHub step summary and uploads the raw reports.

The ship script runs the gate only with `--perf`, and `/yeet --perf` passes the flag. The skill maps the phrase `full yeet` to `--perf`. A normal ship skips the gate to keep the local path short.

## Related

- [benchmarks.md](../dotnet/benchmarks.md): benchmark project classes and invariants
- [shipping.md](shipping.md): ship pipeline and options
