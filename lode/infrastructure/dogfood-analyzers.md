# Dogfood Analyzers
*Updated: 2026-12-23T05:41:27Z*

The repository analyzes its own source with the published `E128.Analyzers`
package. A project reference from the analyzer project to itself is a cycle, so
the build loads staged DLLs from a local folder instead.

## Wiring

`Directory.Build.targets` owns three items:

- A local `ProjectReference` with `OutputItemType="Analyzer"` for every project
  where `IsRoslynComponent` is not `true`.
- A staged `Analyzer` item for every non-test and non-benchmark project when
  `DogfoodAnalyzers` is `true`.
- An `AdditionalFiles` item for `Directory.Packages.props`, because a staged
  DLL does not import the package build targets that E128326 reads.

The staged item stays off by default. A clean checkout builds with no stage
folder, and the main gate stays green.

## Staging

`scripts/dogfood-analyzers.sh` calls the file-based app at
`tools/dogfood-analyzers/Program.cs`. The tool reads the version list from the
NuGet flat container and takes the highest stable entry, downloads the package, copies the
`analyzers/dotnet/roslyn5.12/cs` DLLs into `artifacts/dogfood/analyzers`, and
writes `version.txt`. Pass `--version` to stage a fixed version.

```bash
scripts/dogfood-analyzers.sh
DogfoodAnalyzers=true scripts/build.sh --errors
```

`--local` stages the current Release build instead of the published package.
The command copies the analyzer, fixer, and union DLLs from
`artifacts/bin/<project>/release` and writes `<version>-local` in `version.txt`.
Run a Release build first. A branch can drift past the last release, so the CI
gate uses `--local` and gates the code in the branch.

## CI Gate and Baseline

`scripts/internal/dogfood-check.sh` runs the gate. It builds Release, stages
`--local`, touches tracked C# files so the analyzers rerun, and rebuilds each
project with `DogfoodAnalyzers=true` and `--no-dependencies`. A finding in one
project therefore cannot stop the next project from compiling. It then compares
each finding with `tools/dogfood-analyzers/baseline.txt` by rule, file, message,
and count. Line numbers stay out of the key. `--update` writes the count for
every row, and a row without a count names one occurrence.

The baseline holds every reviewed, accepted finding. A finding outside it fails
the gate. A row that no longer occurs also fails the gate, so the change that
fixed the cause prunes the row with `--update`. Accept a finding only after
review, and state the reason in the pull request.
Fix a finding in source. Do not add a severity override, and do not pin an older
package to hide a finding.

The CI job `Dogfood Analyzers` runs the same script on every push to main.

## Related

- [Analyzer Summary](../dotnet/analyzers/summary.md): project layout and bands.
- [Tooling Home](tooling-home.md): file-based app contract.
