# Package Version Alignment
*Updated: 2026-12-10T21:30:10Z*

Two front ends share one rule. E128326 is the Roslyn analyzer and code fix.
`tools/package-align` is the multi-repo audit and repair CLI. Both call
`CorePackageTrain` in `src/E128.Analyzers/Reliability/`.

## Analyzer And CLI

- E128326 registers `RegisterAdditionalFileAction`. It reports in the compiler
  and the IDE, and its code fix edits the additional document. The package
  build asset adds `Directory.Packages.props` to `AdditionalFiles` when central
  package management is on. See
  [rule-details-package-alignment.md](../dotnet/analyzers/rule-details-package-alignment.md).
- The CLI includes the same catalog source file. It walks one or more
  directories, prints human or JSON output, and rewrites files. It does not need
  a project, a solution, or the analyzer package.
- `scripts/build.sh` runs the CLI check before the build. See Hard Build Gate.

## Membership And Grouping

`CorePackageTrain` holds an explicit list of prefixes that one servicing build
publishes together, plus an exclusion list of packages under those prefixes that
version alone. A pin is eligible only when it belongs to the train and parses as
a plain three-part version of .NET 9 or later. .NET 8 and earlier patch their
train members independently.

A group is the major and minor version plus the chain of `Condition` attributes.
A `net9.0` pin does not compare with a `net10.0` pin. A prerelease, a range, a
floating version, and a property reference stay out.

The target is the highest version in the group. Nothing lowers a pin. Each
conditional duplicate ID stays out of the comparison.

## Commands

```bash
scripts/package-align.sh check            # repository root, exit 1 on findings
scripts/package-align.sh fix --dry-run    # preview the rewrite
scripts/package-align.sh fix              # write the rewrite
scripts/package-align.sh check --json PATH...
dotnet run tools/package-align/Program.cs -- self-test
```

## Hard Build Gate

`scripts/build.sh` runs `scripts/package-align.sh check "$ROOT"` before it
starts the build. A finding stops the build with exit 1. `scripts/check.sh` and
`scripts/ci.sh` call `scripts/build.sh`, so they inherit the gate. A direct
`dotnet build` does not run the CLI gate. A consumer of the E128.Analyzers
package gets the compiler diagnostic from E128326 when the package version
ships the rule.

## Audit Evidence

A scan of `~/repos` on 2026-12-09 read 185 props files and found 45 findings in
42 files. Representative cases:

- `~/repos/sample-service/Directory.Packages.props`: `Microsoft.AspNetCore.Authentication.JwtBearer` at `10.0.5`, while other pins in the major and minor line reach `10.0.13`.
- `~/repos/sample-app/Directory.Packages.props`: `System.Diagnostics.PerformanceCounter` and `System.IO.Hashing` at `10.0.2`, while the line reaches `10.0.7`.
- `~/repos/sample-web/src/Directory.Packages.props`: `Microsoft.AspNetCore.Mvc.Testing` at `10.0.1`, while the major and minor line reaches `10.0.7`.
- `~/repos/sample-cli/Directory.Packages.props`: most pins at `10.0.9` or `10.0.10`, while `System.Formats.Cbor` reaches `10.0.15`.

## Limits

- The rule and the CLI never read a NuGet feed. They cannot prove that the
  target exists for every package. A restore reports NU1102 when it does not.
- A `VersionOverride` in a project file stays outside the rule.
- The CLI reads any directory tree. It skips hidden directories, `bin`, `obj`,
  `artifacts`, and `node_modules`.

## Related

- [rule-details-package-alignment.md](../dotnet/analyzers/rule-details-package-alignment.md): the E128326 detection shape
- [tooling-home.md](tooling-home.md): the C# file-based app contract
- [project-structure.md](../dotnet/project-structure.md): central package management
- [dependency-policy.md](../dependency-policy.md): NuGet selection criteria
