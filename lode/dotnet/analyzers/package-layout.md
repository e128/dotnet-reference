# Analyzer Package Layout
*Updated: 2026-12-28T15:05:32Z*

How the analyzer assembly is built, packed, and loaded. See
[Analyzers](../analyzers.md) for the rule strategy.

## Three Assemblies

The package ships three assemblies:

- `E128.Analyzers` holds the base analyzers and compiles against Roslyn 5.9.
- `E128.Analyzers.CodeFixers` holds the fix providers and compiles against
  Workspaces 5.9.
- `E128.Analyzers.Union` holds the C# 15 rules E128220, E128221, and E128433 to E128437 and compiles against Roslyn 5.12.

The compiler host loads the analyzer assembly. RS1038 forbids a Workspaces
reference in that assembly, so the fix providers live in their own project.

The union and extension-indexer rules need Roslyn 5.12 for the C# 15 syntax
and the typed union case list. Every other rule compiles against 5.9, so the
base rules stay loadable on a .NET SDK 10.0 host.

The fixer and union projects set `RootNamespace` to `E128.Analyzers`. Their
files keep the `E128.Analyzers.Design` namespace, so an analyzer and its fix
provider read alike. The base project declares `InternalsVisibleTo` for both
projects. That exposes the `DiagnosticId` constants, `InModifierHelper`,
`TypeSymbols`, and `ClosedHierarchy`.

The union fix provider does not reference the analyzer type, because the fixer
assembly compiles at 5.9 and the union analyzer needs 5.12. The union rule ids
live in `src/E128.Analyzers.Union/UnionRuleIds.cs`. The fixer project links that
file, so both assemblies carry one internal constant and no literal id. Roslyn
matches a fixer to a diagnostic by id.

`dotnet pack` builds one project, so the base analyzer project runs a
`BuildComponentsBeforePack` target first. That target restores and builds the
fixer project and the union project. Each build passes a distinct global
property, so MSBuild evaluates the project again and imports the NuGet props
that the restore wrote. Without that property, MSBuild reuses the evaluation
from the restore call and the pack fails with CS0518 on a clean checkout.

## NuGet Layout Rule

NuGet defines the analyzer path. `dotnet` is the only allowed framework name,
because Roslyn is the only host that runs an analyzer.

```text
analyzers/{framework_name}{version}/{supported_architecture}/{language}/{name}.dll
```

- Omit the language folder to apply the analyzer to every language.
- Omit the framework folder to apply it to every target.
- A supporting non-DLL file ships through a `.props` or `.targets` file. Put the
  `.props` file in `build/`.
- The pack target places the base and fixer DLLs in both Roslyn folders, and it
  places the union DLL in the 5.12 folder.
- An empty `_._` file packs to `lib/netstandard2.0`. The package has no runtime
  assembly, so the placeholder gives nuget.org a framework to list on the
  Supported Frameworks tab. The nuspec still lists no dependency.

## Per-Roslyn-Version Folders

The package ships one folder per Roslyn band:

```text
analyzers/dotnet/roslyn5.9/cs    base analyzers and fix providers
analyzers/dotnet/roslyn5.12/cs   base analyzers, fix providers, and union rules
```

The SDK computes `CompilerApiVersion` from its Roslyn tasks assembly and picks
exactly one folder per package: the highest versioned folder at or below that
band. A host above 5.12 picks the 5.12 folder.

Two rules follow from that selection:

1. The base DLL must sit in every folder, because the host loads one folder
   only.
2. The package must not use the unversioned `analyzers/dotnet/cs` folder
   beside a versioned folder. The unversioned folder wins, and the versioned
   assembly never loads.

Verified on 2026-11-18 with the .NET SDK 10.0.404 and 11.0.100 hosts:
`roslyn5.9` plus `roslyn5.12` selects 5.9 on the first host and 5.12 on the
second. A folder above the host band, such as `roslyn5.13` on a 5.12 host,
selects nothing.

## Build Metadata

- **Target framework**: every analyzer assembly targets `netstandard2.0`, and
  the package carries one build per Roslyn band. The base build references
  `Microsoft.CodeAnalysis` 5.9.0.0, so a Roslyn 5.9 host loads it. The union
  build references 5.12.0.0, so only a 5.12 host loads it. Roslyn loads an
  assembly built on an older band into a host on that band or above. It never
  loads one into an older host. That host reports CS9057 and loads no rule from
  the assembly.
- **SDK roll forward**: `global.json` sets `latestPatch`. A new SDK patch keeps
  analyzer output stable, because a feature-band bump needs an edit to the pin.
- **Banned symbols**: the root `BannedSymbols.txt` holds the repo-wide ban list.
  `Directory.Build.props` adds it to every project as an `AdditionalFiles` item,
  and `Microsoft.CodeAnalysis.BannedApiAnalyzers` reads it. The list is
  repo-local policy. The E128.Analyzers package does not pack it.
- **Analyzer authoring rules**: `Microsoft.CodeAnalysis.Analyzers` is pinned in
  `Directory.Packages.props` and referenced with `PrivateAssets="all"`. The RS
  rule set then follows one explicit version, not the transitive one inside the
  Roslyn band.
- **Test parallelism**: every test compiles a project. `xunit.runner.json` caps
  the analyzer test project at four threads to hold peak memory down.

## Compiler Host Guard

`build/E128.Analyzers.targets` checks the compiler host before it runs. The
package packs that file to `build`, so every consumer imports it. The
repository imports the local file from `Directory.Build.targets`, because the
repository does not reference its own package.

The target `E128CheckCompilerVersion` runs before `CoreCompile`. It reads the
version of `Microsoft.CodeAnalysis.dll` beside the compiler. It fails with
`E128PKG0001` when the version is below `5.9`, and the message names the host
version and the fix.

The target tests `$(RoslynTargetsPath)/bincore` first and then
`$(RoslynTargetsPath)`. Those paths cover the dotnet SDK and Visual Studio
MSBuild. The target skips the check when neither file exists, so it never
blocks a host it cannot read.

The version in the targets file must equal the base
`Microsoft.CodeAnalysis.CSharp` pin in `Directory.Packages.props`. A Roslyn
bump changes both.

## Roslyn Band Check

`scripts/internal/roslyn-band-check.sh` checks every `Microsoft.CodeAnalysis*`
pin that loads into a compiler host. Its `PINS` table names each pin and its
band source:

| Project                     | Package                                   | Band source                         |
| --------------------------- | ----------------------------------------- | ----------------------------------- |
| `E128.Analyzers`            | `Microsoft.CodeAnalysis.CSharp`           | Lowest folder, equal                |
| `E128.Analyzers.CodeFixers` | `Microsoft.CodeAnalysis.CSharp.Workspaces` | Lowest folder, equal               |
| `E128.Analyzers.Union`      | `Microsoft.CodeAnalysis.CSharp`           | Folder that packs the union, equal  |
| `E128.Analyzers`            | `Microsoft.CodeAnalysis.CSharp.CodeStyle` | SDK compiler from `global.json`, at or below |

The `EXEMPT` list names the meta-analyzer and test-harness pins. A new
`Microsoft.CodeAnalysis*` pin in neither list fails the check. The check also
compares the lowest folder with the consumer host guard in the package targets.
It resolves each pin with MSBuild evaluation, so it runs in about a second.

The base build packs into `roslyn5.9`, so its `Microsoft.CodeAnalysis.CSharp`
pin must stay on 5.9. The fixer build packs there too, so its Workspaces pin
must match. A drifted pin ships a 5.12 assembly into the 5.9 folder, and a .NET
SDK 10.0 host rejects it with CS9057. A Renovate bump caused that failure in
versions 3.5.0 through 3.5.4. A later drift hit the unchecked union pin.

The check runs in `scripts/check.sh` (the `roslyn-band` gate, also in the ship
plan for a pin change) and in `scripts/analyzer-package-test.sh`. `--self-test`
covers the band comparison. A change to a pin therefore fails before the push.
A package pin raised to the current Roslyn band for a feature change is the
usual cause. Restore the 5.9 pins in `Directory.Packages.props`.

The script checks the packed archive for analyzer assemblies, build targets, the license, the README, and the framework placeholder.
It rejects misplaced analyzer assemblies, runtime DLLs, repository policy files, and dependencies in the nuspec.

The script builds one consumer on each band. It checks for `E128003` on both bands and `E128220` on the .NET 11 host.
The consumer builds fail verification if they report an analyzer load or execution error.
The CI package job runs on every push to main and installs both SDKs.

## Transitive Pinning Guidance

The package README contains transitive pinning guidance for library authors.
`E128TransitivePinningGuidance` prints its link through an MSBuild `Message`
before `Pack`. The message uses high importance. It is not a warning, an error,
or a Roslyn diagnostic.

The package places the targets file in both `build` and `buildMultiTargeting`.
The second folder lets a multi-target project run the target in its outer
build, where `Pack` runs. The target runs for a packable C# project when Central
Package Management and transitive pinning are enabled. It skips design-time builds and projects that
suppress package dependencies. Ordinary builds stay silent. The target also
runs during `Pack` with `NoBuild=true`. Enabled pinning alone does not prove
that a package was promoted to an explicit dependency.

`scripts/analyzer-package-test.sh` checks the activation conditions with
MSBuild fixtures, then packs the targets file and restores it into single-target
and multi-target consumers from a local feed. The cases treat warnings as
errors, and the multi-target cases fail when the `buildMultiTargeting` asset is
missing. The CI workflow runs the script after SDK setup. The script changes no
production project, downloads no package, and removes its temporary fixtures.

The target does not change dependencies or apply `PrivateAssets="all"`.
The README distinguishes runtime dependencies from the development-only
E128.Analyzers reference. See [the candidate decision](../analyzer-candidates/skipped-decisions.md#nuget-transitive-pinning)
for the Roslyn boundary and the checks that NuGet already owns.

## Package Metadata

`src/E128.Analyzers/E128.Analyzers.csproj` sets the packaging flags. Each flag
has one job.

| Property                          | Value       | Effect                                                        |
| --------------------------------- | ----------- | ------------------------------------------------------------- |
| `IncludeBuildOutput`              | `false`     | Packs DLLs through `PackagePath`, not through `lib`            |
| `DevelopmentDependency`           | `true`      | Marks the package as a development dependency                 |
| `SuppressDependenciesWhenPacking` | `true`      | Omits dependencies from the nuspec                            |
| `PackageLicenseExpression`        | `MIT`       | Declares MIT in the nuspec and packs the MIT LICENSE file     |
| `PackageReadmeFile`                | `README.md` | Publishes the rule tables to nuget.org                         |

`SuppressDependenciesWhenPacking` is the mechanism that keeps
`Microsoft.CodeAnalysis.CSharp` out of the consumer graph. Do not rely on a
`PrivateAssets` entry on that reference instead.

A consumer inside this repository references the analyzer project directly:

```xml
<ProjectReference Include="src/E128.Analyzers/E128.Analyzers.csproj"
                  OutputItemType="Analyzer"
                  ReferenceOutputAssembly="false" />
```

`Directory.Build.targets` adds that item for every project except the analyzer
itself. A consumer outside the repository takes a plain `PackageReference`,
because the DLL sits under a Roslyn-versioned analyzer folder.

The repository does not reference the published package. It imports
`src/E128.Analyzers/build/E128.Analyzers.targets` directly in
`Directory.Build.targets`. A second copy of the analyzer DLLs from the package
collides with the local copy in the compiler load context, and that collision
produced `AD0001` on the main build.

## Analyzer Dependencies

The package carries no third-party assembly. The configuration-key rule reads
appsettings files with `AppSettingsKeyReader`, a small hand-written scanner in
`src/E128.Analyzers/Reliability`. It replaced a `System.Text.Json` reference and
a closure of nine more DLLs. That closure risked a version clash with the
copy that the compiler host loads.

- A `dotnet pack` listing shows the analyzer DLL, the code fixer DLL, the README,
  and the `lib/netstandard2.0/_._` placeholder.
- The package ships no `.globalconfig`, `.editorconfig`, or `Directory.Build.props`.
  A repository severity rule must never reach a consumer, because the consumer
  configures its own rules. The pack items in the csproj are the source of truth.
- `SuppressDependenciesWhenPacking` keeps the nuspec free of a dependency list.

## Related

- [Analyzers](../analyzers.md): rule strategy and configuration
- [Project Structure](../project-structure.md): solution format and build props
- [Release Tracking](../release-tracking.md): Shipped and Unshipped files
