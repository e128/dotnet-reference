# Architecture Testing
*Updated: 2026-12-23T05:58:23Z*

## Overview

`tests/Architecture.Tests/` uses [TngTech.ArchUnitNET](https://github.com/TngTech/ArchUnitNET) to enforce structural invariants at the assembly and namespace level. Tests run in the CI suite through xUnit v3 and analyze compiled IL using Mono.Cecil.

## Package

- `TngTech.ArchUnitNET.xUnitV3`: xUnit v3 integration (includes core and assertions). Version pinned in `Directory.Packages.props`.

The test project references every production project under `src/`. Two models exist:

- `ArchitectureBaseline` loads only the Core assembly (`typeof(Greeter).Assembly`). The layer, naming, sealed, and service rules use it.
- `ProjectReferenceBaseline` loads every production assembly by name. `ProjectBoundaryTests`, `DirectReferenceBoundaryTests`, and `CategoryDependencyTests` use it.

ArchUnit loads some assemblies by name. A `ProjectReference` for such an assembly carries `TreatAsUsed="true"`, because the compiler sees no type use. The reference stays in the build, so `Assembly.Load` resolves it at runtime.

## How It Works

ArchUnitNET loads compiled assemblies via Mono.Cecil and builds an in-memory architecture model (`ArchUnitNET.Domain.Architecture`). Tests define rules using a fluent API and check them against the model. Failures throw `FailedArchRuleException`, which xUnit reports as test failures.

### Architecture Baseline

`ArchitectureBaseline.cs` loads the Core assembly once per test run (static field). All test classes reference this shared instance to avoid repeated IL parsing.

```csharp
public static readonly Architecture Instance =
    new ArchLoader()
        .LoadAssemblies(typeof(Greeter).Assembly)
        .Build();
```

### Fluent Rule API

Rules are defined using `ArchRuleDefinition` static methods:

```csharp
using static ArchUnitNET.Fluent.ArchRuleDefinition;

IArchRule rule = Types()
    .That().ResideInNamespace("E128.Reference.Core.Models")
    .Should().NotDependOnAny(
        Types().That().ResideInNamespace("E128.Reference.Core.Services"));

rule.Check(Architecture);
```

## Current Rules

### Layer Dependencies (`LayerDependencyTests`)

Enforces dependency direction: Models depend on nothing, Services depend on Models and Repositories, Repositories depend on Models.

- Models must not depend on Services
- Models must not depend on Repositories
- Repositories must not depend on Services

### Naming Conventions (`NamingConventionTests`)

- Interfaces must start with "I"
- Concrete classes must not use interface naming pattern (`I[A-Z][a-z]...`)

### Sealed Classes (`SealedClassTests`)

- All non-abstract classes must be sealed (project convention to favor immutability)

### Service Patterns (`ServicePatternTests`)

- Service classes (in `Services` namespace) must implement `IGreetingService`
- Service classes must have "Service" suffix
- Repository classes (in `Repositories` namespace) must implement `IGreetingRepository`

### Project Boundaries (`ProjectBoundaryTests`)

Each production assembly has one rule. The rule forbids a dependency on a production assembly outside the transitive `ProjectReference` closure of the project. An analyzer reference with `ReferenceOutputAssembly="false"` is not a compile reference, so it is not in the closure.

```mermaid
graph LR
    CodeFixers[E128.Analyzers.CodeFixers] --> Analyzers[E128.Analyzers]
    Union[E128.Analyzers.Union] --> Analyzers
    Cli[E128.Reference.Cli] --> Core[E128.Reference.Core]
    Web[E128.Reference.Web] --> Core
```

The allowed graph is a literal baseline. The tests never compute it from the current graph. A type dependency on an assembly outside the baseline closure fails a rule until a reviewer updates the baseline. A new `ProjectReference` without a type dependency does not fail a boundary rule. `ProjectReferenceGraphTests` catches that case. Compare the evaluated graph with the baseline when a project or reference file changes.

### Direct Reference Boundaries (`DirectReferenceBoundaryTests`)

Each production project may use only the assemblies in its direct `ProjectReference` list. The rule reads the frozen `ProjectReferenceGraphTests.DirectReferences` map and fails when a project uses a first-party production assembly that it reaches only through a transitive reference. A direct reference grants no access to its own dependencies.

### Category Dependencies (`CategoryDependencyTests`)

Each analyzer category folder is a namespace under `E128.Analyzers`. A type in one category must not depend on a type in a sibling category. The exception list names the shared helper types that cross a category boundary:

- `Testing.XunitTestHelper` for the categories that skip test compilations.
- `Testing.AssertionDelegates` for `Reliability`.
- `Security.FipsSymbolHelpers` for `Performance` and `Reliability`.
- `Reliability.AngleSharpCollections` for `Performance`.
- `Reliability.AsyncContractGuard` and `Style.SequentialRenameFixAllProvider` for `Design`.
- `Design.ConcreteOnlyDiRegistrationAnalyzer` and `Performance.LoopHoistHelper` for `Reliability`.

### Project Reference Graph (`ProjectReferenceGraphTests`)

These tests hold a frozen map of the direct production `ProjectReference` edges of each production project, keyed by assembly name.

- The edge test reads each project file under `src/` and compares the `ProjectReference` file stems with the map. It splits each `Include` on both `\` and `/`, so it also runs on Linux.
- The discovery test compares the `.csproj` stems under `src/` with the map keys plus an exclusion list.

Both tests read files without MSBuild evaluation. A conditional `ProjectReference`, or an untracked `.csproj` under `src/`, fails them until a reviewer updates the map. The analyzer references that `Directory.Build.targets` injects are not in a project file, so the map omits them.

### Project Inventory (`ProjectInventoryTests`)

These tests keep the boundary baseline complete. They hold two frozen literal lists: the expected production assemblies and the expected boundary rule names. The lists stay separate from `ProjectReferenceBaseline` and `ProjectBoundaryTests`, which they verify.

- `ProjectReferenceBaseline` loads exactly the expected assemblies.
- Each expected assembly loads and contains types.
- `ProjectBoundaryTests` has one rule for each expected subject.

The inventory checks snapshot consistency. The discovery test in `ProjectReferenceGraphTests` finds a new project. A new production project needs a reviewer to update the inventory, the baseline, the graph map, and the rules together.

Coverage instrumentation injects a tracker type with one full name into each instrumented assembly. ArchUnitNET merges that type across assemblies, so the rules exclude the `Microsoft.CodeCoverage.Instrumentation.Static.Tracker` namespace. Without the exclusion, `scripts/coverage.sh` fails the boundary rules.

## Dependency And File Shape Gates

Three tests read repository files without MSBuild evaluation. Each one fails with the offending path, so a reviewer sees the file and the expected state.

- `PackageReferenceTests` holds the frozen list of project to package edges. A new `PackageReference`, or a removed one, needs an entry in the list. A second test requires every central pin to use an exact version, so no range or floating pin enters the graph. Central package management already rejects an unpinned reference, so the edge list is the part that needs a gate.
- `FileLengthTests` ratchets the length of each file under `src/`. A file above the ceiling needs an entry that records its current length, and the entry is a hard upper bound. Split the file, or raise the entry in the same change that explains the growth.
- `DocumentationTests` keeps the hand-written pages under `docs/` true: a relative link resolves, a cited `scripts/` path exists, and a cited rule ID appears in `AnalyzerReleases.Shipped.md` or `AnalyzerReleases.Unshipped.md`.
- `AnalyzerStructureTests` bans a private `Unwrap` helper and the generic names `IsDisposable`, `IsTaskLike`, and `Implements`. A local copy of a shared type query fails the gate. Name the contract, or call the shared helper.

## Adding New Rules

1. Create a new test class in `tests/Architecture.Tests/`
2. Reference `ArchitectureBaseline.Instance`, or `ProjectReferenceBaseline.Instance` for a rule across assemblies
3. Define rules using `ArchRuleDefinition` fluent API
4. Tag with `[Trait("Category", "CI")]`
5. If analyzing additional assemblies, add a `ProjectReference` to the target project **and** load its assembly in `ArchitectureBaseline`
6. Mark a load-by-name reference with `TreatAsUsed="true"` for the ReferenceTrimmer gate

## Repository Root Discovery

`RepositoryLayout` locates the repository root once, by walking up from `AppContext.BaseDirectory` until it finds `E128.Reference.slnx`. It also lists the source files under `src/` and skips build output. Use `RepositoryLayout.Root` and `RepositoryLayout.SourceFiles()`. Do not add a private copy of either helper.

Do not walk up from `[CallerFilePath]`. Deterministic builds map source paths to a fixed root such as `/_/`. The walk then finds no repository marker and fails in CI while passing locally.

## Key Namespaces

| Using                                          | Purpose                                |
| ---------------------------------------------- | -------------------------------------- |
| `ArchUnitNET.Fluent`                           | `IArchRule` and fluent builders        |
| `ArchUnitNET.xUnitV3`                          | `.Check()` extension for xUnit         |
| `static ArchUnitNET.Fluent.ArchRuleDefinition` | `Types()`, `Classes()`, `Interfaces()` |
| `ArchUnitNET.Loader`                           | `ArchLoader` for IL loading            |
| `ArchUnitNET.Domain`                           | `Architecture` model type              |

## Related

- [Testing](testing.md)
- [Project Structure](project-structure.md)
- [Analyzers](analyzers.md)
