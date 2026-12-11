# Dogfood Analyzers
*Updated: 2026-12-11T00:42:37Z*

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

## Findings Backlog

The first staged run (version 3.26.0) reports about 290 findings in the analyzer,
code fixer, union, and tool projects. The largest groups are E128199,
E128061, E128066, E128074, E128152, E128029, E128106, E128027, and E128052.
Many are analyzer-shaped code that the rules read as production code.

The backlog is a work queue, not a gate. Fix a finding in source. Do not add a
severity override, and do not pin an older package to hide a finding. Turn the
staged item on in CI when the backlog reaches zero.

## Related

- [Analyzer Summary](../dotnet/analyzers/summary.md): project layout and bands.
- [Tooling Home](tooling-home.md): file-based app contract.
