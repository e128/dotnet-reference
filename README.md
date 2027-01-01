# E128.Reference: source repository for the E128.Analyzers NuGet package

[![CI](https://github.com/e128/dotnet-reference/actions/workflows/ci.yml/badge.svg)](https://github.com/e128/dotnet-reference/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/v/E128.Analyzers?logo=nuget&label=E128.Analyzers)](https://www.nuget.org/packages/E128.Analyzers/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](./src/E128.Analyzers/LICENSE)
[![License: MITNC](https://img.shields.io/badge/License-MITNC-blue.svg)](./LICENSE)
[![.NET 11](https://img.shields.io/badge/.NET-11.0-512BD4)](https://dotnet.microsoft.com/)

## E128.Analyzers

This repository is the source for [**E128.Analyzers**](https://www.nuget.org/packages/E128.Analyzers/).
The package holds Roslyn analyzers and code fixes that enforce opinionated .NET conventions at compile time.

Documentation lives at [e128.github.io/dotnet-reference](https://e128.github.io/dotnet-reference/):
install steps, the rule catalog, code fixes, configuration, and the changelog.

```bash
dotnet add package E128.Analyzers
```

### Install With a Coding Agent

Paste this prompt into a coding agent in the repository you want to check:

```text
Add the latest stable E128.Analyzers package to this repository. Resolve the version from nuget.org only, and write the exact version number. Never use a floating version.

Add one `<PackageReference Include="E128.Analyzers" PrivateAssets="all" />` to the root `Directory.Build.props`, inside an existing analyzer `ItemGroup` when one exists, in alphabetical position. Create the file if it is missing. Leave every other analyzer where it is.

If this repository uses Central Package Management, add one `PackageVersion` entry to `Directory.Packages.props`. Never duplicate a version entry. Otherwise set `Version` on the reference.

If `nuget.config` defines more than one package source, add a `packageSourceMapping` entry that maps `E128.*` to nuget.org.

In the root `.editorconfig`, under `[*.cs]`, set these categories to `error` and set `e128_max_complexity = linear`:

dotnet_analyzer_diagnostic.category-E128-Design.severity = error
dotnet_analyzer_diagnostic.category-E128-Maintainability.severity = error
dotnet_analyzer_diagnostic.category-E128-Performance.severity = error
dotnet_analyzer_diagnostic.category-E128-Reliability.severity = error
dotnet_analyzer_diagnostic.category-E128-Security.severity = error
dotnet_analyzer_diagnostic.category-E128-Style.severity = error
dotnet_analyzer_diagnostic.category-E128-Testing.severity = error
dotnet_analyzer_diagnostic.category-E128-Unsafe.severity = error
e128_max_complexity = linear

If the root `.editorconfig` does not exist, create it with `root = true`. Preserve the existing settings and every non-E128 analyzer severity.

Do not fix source findings, suppress or downgrade E128 rules, or change other analyzer severities.

Run the Release build of the solution at the repository root. Report the package version, the project count, the build status, and warning and error totals. In the terminal summary, list each E128 rule with errors as `E128xxx: <count> errors, <brief description of required behavior>`. Count each diagnostic once when output repeats it. Leave every finding unfixed unless I approve a fix.
```

`e128_max_complexity` sets the algorithm level. `linear` is the strictest tier and reports linearithmic or worse code. Other tiers: linearithmic, quadratic, cubic, exponential.

### Express Mode Prompt

This prompt installs the package, fixes every finding, and removes the package in one run.
Paste it into a coding agent in the repository you want to clean.
The source fixes stay. The analyzer and its configuration do not.

```text
Install the latest stable E128.Analyzers package, fix every finding, then remove the package. Run this prompt once.

Step 1: install the analyzer.
Add the latest stable E128.Analyzers package to this repository. Resolve the version from nuget.org only, and write the exact version number. Never use a floating version.

Add one `<PackageReference Include="E128.Analyzers" PrivateAssets="all" />` to the root `Directory.Build.props`, inside an existing analyzer `ItemGroup` when one exists, in alphabetical position. Create the file if it is missing. Leave every other analyzer where it is.

If this repository uses Central Package Management, add one `PackageVersion` entry to `Directory.Packages.props`. Never duplicate a version entry. Otherwise set `Version` on the reference.

If `nuget.config` defines more than one package source, add a `packageSourceMapping` entry that maps `E128.*` to nuget.org.

In the root `.editorconfig`, under `[*.cs]`, set these categories to `error` and set `e128_max_complexity = linear`:

dotnet_analyzer_diagnostic.category-E128-Design.severity = error
dotnet_analyzer_diagnostic.category-E128-Maintainability.severity = error
dotnet_analyzer_diagnostic.category-E128-Performance.severity = error
dotnet_analyzer_diagnostic.category-E128-Reliability.severity = error
dotnet_analyzer_diagnostic.category-E128-Security.severity = error
dotnet_analyzer_diagnostic.category-E128-Style.severity = error
dotnet_analyzer_diagnostic.category-E128-Testing.severity = error
dotnet_analyzer_diagnostic.category-E128-Unsafe.severity = error
e128_max_complexity = linear

Create the file with `root = true` when it does not exist. Preserve the existing settings and every non-E128 analyzer severity.

Step 2: fix every finding.
Build the Release configuration of the solution at the repository root.
Fix every E128 diagnostic. Apply the offered code fix when one exists. Otherwise write the smallest behavior-preserving change.
Read the rule description before you decide the fix. A rule can encode a correctness constraint, so a guard or a rename is better than a suppression.
Add a suppression only when no correct fix exists. Keep the scope narrow, such as one statement, one member, or one project. Record the rule ID and the reason in the final report.
Do not fix a finding by disabling the rule, downgrading its severity, or excluding the file.

Step 3: prove the tests pass.
Run the full test suite and the repository's own quality gate.
Do not delete, skip, or disable a test.
Do not change an assertion or an expected value to match new output.
Change a test only when a production fix needs a mechanical edit, such as a rename, a signature change, or a moved type. Report every test edit.
Fix the production code until the suite passes. Do not lower a quality gate to make it pass.
Report the test count with the result. A zero test count is not a pass.

Step 4: remove the analyzer.
Remove the analyzer only after the suite passes.
Delete the `PackageReference`, the `PackageVersion` entry, and the `packageSourceMapping` entry that you added.
Delete the E128 category lines and the `e128_max_complexity` key that you added.
Delete every suppression that you added for an E128 rule.
Delete each file that you created only for the analyzer. Restore the original content of each file that you changed only for the analyzer.
Leave the source fixes in place.
Build and run the full test suite again without the analyzer. Both must pass.

Step 5: audit the lode.
If the repository contains a `lode/` directory, read `lode/lode-map.md` and the files that cover the build, the analyzer configuration, and the code you changed.
Update every claim that this run made stale. Bump the timestamp on each file that you verify.
Follow the repository's own Lode method.

Report the package version, the project count, each rule with its findings, each fix by rule, each suppression with its reason, the test results before and after removal, and the lode files that you changed.
```

- Analyzers: [`src/E128.Analyzers/`](src/E128.Analyzers/). The [documentation site](https://e128.github.io/dotnet-reference/) lists every rule.
- Code fixes: [`src/E128.Analyzers.CodeFixers/`](src/E128.Analyzers.CodeFixers/)
- Union rules: [`src/E128.Analyzers.Union/`](src/E128.Analyzers.Union/), the E128220 and E128221 rules at Roslyn 5.12
- Packaging: the package ships the base DLLs under `analyzers/dotnet/roslyn5.9/cs` and `analyzers/dotnet/roslyn5.12/cs`, and the union DLL under `analyzers/dotnet/roslyn5.12/cs`.
- Tests: [`tests/E128.Analyzers.Tests/`](tests/E128.Analyzers.Tests/)
- Release notes: [`AnalyzerReleases.Shipped.md`](src/E128.Analyzers/AnalyzerReleases.Shipped.md)
- Publishing: `.github/workflows/publish.yml` pushes the package to nuget.org after CI passes on a merge to `main`

Report an analyzer defect, or ask for a new rule, in the [issues](https://github.com/e128/dotnet-reference/issues) of this repository.

## Summary

The rest of the repository is a .NET 11 reference application that runs the analyzers on its own code.
It shows conventions for web, CLI, and container applications.
The build uses deny-by-default code analysis with third-party Roslyn analyzers.
Tests run on xUnit v3 with the Microsoft Testing Platform. ArchUnitNET tests check structural invariants.
Central Package Management pins transitive versions, and Renovate updates dependencies.
GitHub Actions publishes the package with OIDC trusted publishing.

The repository also includes an opencode-first development harness for opencode, Codex, and Claude Code with bash scripts, rules, skills, and agents.
It uses the [Lode Coding Toolkit][lode-toolkit] for structured project documentation.

## Quick Start

```bash
# Build
scripts/build.sh

# Test (default: the CI category only)
scripts/test.sh

# Full CI pipeline (shell lint, format, build, and test)
scripts/ci.sh

# Podman
scripts/podman.sh build
scripts/podman.sh test
```

## What Is Included

| Component                     | Description                                                                    |
| ----------------------------- | ------------------------------------------------------------------------------ |
| **E128.Reference.Web**        | Minimal API web app with Kestrel and a health endpoint                         |
| **E128.Reference.Cli**        | System.CommandLine CLI with a `--name` option                                  |
| **E128.Reference.Core**       | Shared library (Greeter service, models, repositories, services)               |
| **E128.Analyzers**            | Roslyn analyzers (E128001 to E128325), published to nuget.org                  |
| **Documentation site**        | Generated GitHub Pages docs ([site](https://e128.github.io/dotnet-reference/)) |
| **E128.Analyzers.CodeFixers** | Code fix providers for the analyzer rules, shipped in the same package         |
| **E128.Analyzers.Union**      | Union rules E128220 and E128221, Roslyn 5.12 and later                         |
| **E128.Reference.Tests**      | xUnit v3 and MTP with the CI, Podman, and Manual test categories               |
| **Architecture.Tests**        | ArchUnitNET structural invariant tests (layers, naming, sealed)                |
| **E128.Analyzers.Tests**      | Analyzer and code fix unit tests                                               |
| **E128.Reference.Cli.Tests**  | Unit tests for the CLI app                                                     |
| **E128.Reference.Core.Tests** | Unit tests for the Greeter, GreetingService, and repositories                  |
| **E128.Benchmarks**           | BenchmarkDotNet starter benchmarks for Core, the Web endpoints, and analyzers  |
| **Podman**                    | Hardened Resolute multi-stage Dockerfile and compose.yaml                      |
| **Bash scripts**              | Build, test, format, CI, Podman, and lode tasks ([catalog](scripts/README.md)) |
| **Coding harnesses**          | opencode, Codex, and Claude Code share rules, hooks, skills, and agents        |
| **CI/CD**                     | GitHub Actions CI and NuGet trusted publishing                                 |
| **Renovate**                  | Automatic dependency updates with grouped PRs and a security bypass            |
| **Lode**                      | Structured documentation with the [Lode Coding Toolkit][lode-toolkit]          |

## Prerequisites

### Required

| Tool         | Version | macOS                        | Ubuntu/Debian                    | Windows                                  |
| ------------ | ------- | ---------------------------- | -------------------------------- | ---------------------------------------- |
| .NET SDK     | 11.0+   | `brew install dotnet`        | [Microsoft docs][dotnet-install] | `winget install Microsoft.DotNet.SDK.11` |
| bash         | 4.0+    | `brew install bash`          | Included (5.1+)                  | WSL2 recommended                         |
| shellcheck   | 0.11.0+ | `brew install shellcheck`    | `sudo apt install shellcheck`    | WSL2 recommended                         |
| ripgrep (rg) | 14+     | `brew install ripgrep`       | `sudo apt install ripgrep`       | `winget install BurntSushi.ripgrep.MSVC` |
| fd           | 9+      | `brew install fd`            | `sudo apt install fd-find`       | `winget install sharkdp.fd`              |
| jq           | 1.7+    | `brew install jq`            | `sudo apt install jq`            | `winget install jqlang.jq`               |
| Podman       | 4+      | `brew install podman`        | `sudo apt install podman`        | `winget install RedHat.Podman`           |

[dotnet-install]: https://learn.microsoft.com/en-us/dotnet/core/install/linux
[lode-toolkit]: https://fjzeit.github.io/lode

### Optional

| Tool               | Purpose                             | Install                                                  |
| ------------------ | ----------------------------------- | -------------------------------------------------------- |
| dotnet-outdated    | NuGet update checker                | `dotnet tool install -g dotnet-outdated-tool`            |

> **Note (macOS):** The default `/bin/bash` on macOS is version 3.2. Install bash 5 or later with Homebrew and put `/opt/homebrew/bin/bash` before `/bin/bash` in `$PATH`.

> **Note (Ubuntu):** The `fd` package is named `fd-find` and its binary is `fdfind`. Create an alias: `ln -s $(which fdfind) ~/.local/bin/fd`.

> **Note (macOS and Podman):** Podman needs a Linux VM on macOS and does not bundle one. After install, run `podman machine init && podman machine start`.

## Project Structure

```
.
├── .agents/                  # Codex discovery root
│   └── skills -> ../.opencode/skills # Shared skill directory
├── .claude/                  # Claude Code compatibility
│   ├── agents -> ../agents   # Agent definitions
│   ├── rules -> ../rules     # Claude Code discovery link to the canonical rules
│   ├── settings.json         # Permissions and hook config
│   └── skills -> ../.opencode/skills # Shared skill directory
├── .codex/                   # Codex harness
│   ├── agents/               # Generated custom agent definitions
│   ├── config.toml           # Sandbox, permissions, and Roslynk MCP config
│   ├── hooks.json            # Guardrail hook mapping
│   └── rules/                # Ask-tier execpolicy rules
├── .editorconfig             # Code style (120 char, 4-space, file-scoped ns)
├── .globalconfig             # Analyzer severities (deny-by-default)
├── .github/workflows/ci.yml  # GitHub Actions CI
├── .github/workflows/publish.yml # NuGet trusted publishing
├── .gitleaks.toml            # Secret scan config
├── .mcp.json                 # Claude Code MCP server config (Roslynk)
├── .opencode/                # Primary opencode harness
│   ├── agent-assets/         # Generated agent asset copies
│   ├── agents/               # Generated agent definitions
│   ├── hooks/                # Shared guardrail hooks
│   ├── plugins/              # opencode guardrail plugin
│   ├── skills/               # Shared skill directories
│   └── tmp/                  # Session artifacts (gitignored)
├── AGENTS.md                 # Cross-harness AI instructions
├── agents/                   # Agent source of truth
├── Directory.Build.props     # Shared build properties
├── Directory.Build.targets   # Conditional targets (test project config)
├── Directory.Packages.props  # Central package versions
├── Dockerfile                # Multi-stage web app image
├── compose.yaml              # Container orchestration
├── E128.Reference.slnx       # Solution file
├── global.json               # SDK version and MTP test runner config
├── benchmarks/
│   └── E128.Benchmarks/      # BenchmarkDotNet starter benchmarks
├── docs/                     # Architecture and guide documents
├── dotnet-tools.json         # Repository-local .NET tool manifest
├── lode/                     # Project knowledge documentation
├── nuget.config              # Single source, source mapping, and 72-hour publish age
├── opencode.json             # opencode v2 config: model, instructions, MCP, permissions, policies
├── plans/                    # Structured planning documents
├── prompts/                  # Lode system prompt and sample prompts
├── renovate.json             # Renovate dependency update config
├── rules/                    # Canonical rule files shared by all three harnesses
├── scripts/                  # Bash development scripts ([catalog](scripts/README.md))
├── src/
│   ├── E128.Analyzers/       # Roslyn analyzers, Roslyn 5.9 band (published NuGet package)
│   ├── E128.Analyzers.CodeFixers/ # Code fix providers, Roslyn 5.9 band
│   ├── E128.Analyzers.Union/ # Union rules E128220 and E128221, Roslyn 5.12 band
│   ├── E128.Reference.Core/  # Shared library
│   ├── E128.Reference.Web/   # ASP.NET Core minimal API
│   └── E128.Reference.Cli/   # System.CommandLine CLI
└── tests/
    ├── Architecture.Tests/       # ArchUnitNET structural invariants
    ├── E128.Analyzers.Tests/     # Analyzer unit tests
    ├── E128.Reference.Cli.Tests/ # CLI unit tests
    ├── E128.Reference.Core.Tests/# Core library unit tests
    └── E128.Reference.Tests/     # Web integration tests (xUnit v3 and MTP)
```

## Analyzer Configuration

The repository uses a **deny-by-default** analyzer strategy:

- `dotnet_analyzer_diagnostic.severity = error` makes each diagnostic an error unless a rule overrides it
- Third-party analyzer packages (see [`Directory.Packages.props`](./Directory.Packages.props)) add more than 1000 rules
- `.globalconfig` sets every off-by-default rule to `error`, and its `Not Enabled` section lists each rule left below `error` with a reason
- Test projects use a separate `tests/.globalconfig` at `global_level = 101` for test overrides

### Analyzer Packages

| Package                                     | Focus                    |
| ------------------------------------------- | ------------------------ |
| Meziantou.Analyzer                          | General best practices   |
| Microsoft.VisualStudio.Threading.Analyzers  | Threading correctness    |
| Roslynator.Analyzers                        | Code style and quality   |
| Roslynator.CodeAnalysis.Analyzers           | Advanced code analysis   |
| Roslynator.Formatting.Analyzers             | Formatting consistency   |
| SharpSource                                 | Common pitfalls          |
| SonarAnalyzer.CSharp                        | Security and reliability |

## Testing

Tests run on **xUnit v3** with the **Microsoft Testing Platform** (MTP) runner:

```bash
# Run CI tests (default category)
scripts/test.sh

# Run one test class (bare or fully qualified name)
scripts/test.sh E128.Reference.Core.Tests.GreeterTests

# Run all tests, including Podman and Manual
scripts/test.sh --all

# Verbose output (human-readable)
scripts/test.sh --verbose
```

Test categories:

- `[Trait("Category", "CI")]`: runs in the CI pipeline. Each test must be fast and deterministic.
- `[Trait("Category", "Podman")]`: builds and tests the container image. Podman must be installed.
- `[Trait("Category", "Manual")]`: needs an external dependency or a manual setup step.

## Podman

```bash
# Build, run, and test (scripts/podman.sh)
scripts/podman.sh build
scripts/podman.sh run
scripts/podman.sh test
scripts/podman.sh stop

# Or use podman compose directly
podman compose up -d
curl http://localhost:8080/health
# → Healthy
podman compose down
```

## CI/CD

**GitHub Actions** (`.github/workflows/ci.yml`) runs on a push to `main`, on a weekly schedule, and on manual dispatch. Branch pushes and pull requests do not trigger a run. A concurrency group cancels an in-flight run on the same ref when a new push arrives.

Six jobs run in parallel:

1. **Format Check**: `dotnet format --verify-no-changes`
2. **Release Build + Gates**: change integrity, analyzer version bump, a Release build, and the rule-count and severity policy
3. **Build + Test + Coverage**: a Debug build, CI-category tests with coverage, and an 80% line and assembly coverage gate
4. **Analyzer Package Guidance**: `scripts/analyzer-package-test.sh` packs the package, checks its assets, and builds one consumer on each Roslyn band
5. **Dogfood Analyzers**: `scripts/internal/dogfood-check.sh` rebuilds every project with the staged analyzers and fails on a finding outside the checked-in baseline
6. **Lint + Scan**: `scripts/lint-shell.sh` runs shellcheck over every tracked shell script. The job then checks that the opencode and Codex agent mirrors are current, verifies harness config parity and every guardrail hook referenced by the plugin exists, and runs a gitleaks scan over the full git history

**NuGet publishing** (`.github/workflows/publish.yml`) starts when the CI workflow completes with success on `main`. A failed CI run skips publishing. The workflow uses OIDC trusted publishing, so it needs no API key. It skips the push when the version already exists on nuget.org. One publish runs at a time, and a successful push creates the `v<version>` tag at the tested commit.

## dotnet-overhaul Skill

The [`dotnet-overhaul`](.opencode/skills/dotnet-overhaul/) skill is a portable .NET overhaul loop for opencode and other coding agents.
It modernizes language usage and enforces strict code analysis.
It also reviews performance, concurrency, and security, and it verifies that all tests pass.
Copy it into any .NET repository and run it there.

**Opinionated.** The skill enforces fixed conventions: deny-by-default analyzers, immutability, the MTP test runner, and strict analysis. Edit `conventions.md` after you copy the skill to match your project.

**Iterative.** For a first large overhaul, run the skill several times. Approve a subset of findings per run, commit, then run again. After the codebase is clean, run the skill periodically to catch drift from new code, updated analyzers, or a TFM upgrade.

### Install

```bash
# Run this from inside your target repository
cp -r /path/to/dotnet-reference/.opencode/skills/dotnet-overhaul .opencode/skills/
```

The skill includes its own scripts, pattern files, and conventions template. It needs no other file from this repository.

### Run

Create a branch first, because the skill changes many files across the codebase:

```bash
git checkout -b refactor/dotnet-overhaul

# Then in opencode
/dotnet-overhaul
/dotnet-overhaul src/MyProject
```

### Customize

After you copy the skill, you can edit these files in `.opencode/skills/dotnet-overhaul/`:

| File             | Purpose                                                                                     |
| ---------------- | ------------------------------------------------------------------------------------------- |
| `conventions.md` | Project coding standards, analyzer overrides, auto-approved fixes, and test relaxations     |
| `lessons/*.md`   | Known false positives and compiler edge cases found during overhaul runs                    |

The skill detects the test framework, the solution format, and the analyzer configuration.
The external agents (`build-validator`, `sme-researcher`, `tdd-loop-optimizer`) are optional, so the skill works without them.

## Contributing

Issues and pull requests are welcome. For a large change, open an issue first to discuss the approach.

## Acknowledgements

The performance rule set and its measurement method take inspiration from
[BlazingFastDotnet](https://github.com/EgorBo/BlazingFastDotnet).

The threading rule set takes inspiration from the
[Microsoft.VisualStudio.Threading.Analyzers](https://microsoft.github.io/vs-threading/analyzers/index.html)
rules (VSTHRD) in [vs-threading](https://github.com/microsoft/vs-threading), which Microsoft
publishes under the MIT license. The E128 rules are independent implementations written from the
public rule documentation and tests. They use their own IDs and messages.

## License

The E128.Analyzers package and its source and tests (`src/E128.Analyzers/`,
`src/E128.Analyzers.CodeFixers/`, `src/E128.Analyzers.Union/`,
`tests/E128.Analyzers.Tests/`, and `tests/Corpus/`) are licensed under the
[MIT License](./src/E128.Analyzers/LICENSE).

Every other file in this repository is licensed under [MITNC-1.0](./LICENSE).
