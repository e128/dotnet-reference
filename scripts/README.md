# Scripts

Bash scripts (`.sh`) live in `scripts/`. Run `scripts/help.sh` for a live catalog.

A new automation starts as a C# file-based app under `tools/`, not here. This directory holds the shim that forwards to a tool, and the text pipeline too small to earn a compile step. See [Tooling Home](../lode/infrastructure/tooling-home.md).

## Requirements

| Tool         | Minimum | Current stable (2026-10) | Why this floor                                                       |
| ------------ | ------- | ------------------------ | -------------------------------------------------------------------- |
| `bash`       | 4.0     | 5.3                      | `mapfile` and `declare -A` need 4.0. macOS ships 3.2 at `/bin/bash`. |
| `shellcheck` | 0.11.0  | 0.11.0                   | The lint gate runs at `-S warning`. CI pins 0.11.0 by SHA256.        |
| `nu`         | 0.117.0 | 0.117.0                  | The site generator lives in `scripts/site/` and runs on Nushell.      |

The site generator is the only Nushell code in the repository. CI installs the
pinned release by SHA256. See [GitHub Pages](../lode/infrastructure/github-pages.md).

`scripts/lib.sh` re-execs under Homebrew Bash when the interpreter is older
than 4.0. Run every script by its own path. A login shell that resolves the
system Bash first defeats the re-exec.

Bash 5.3 adds fork-free command substitution, `${ cmd; }`. Prefer it in a new
hot loop. Keep the 4.0 floor until the repository drops the older interpreters.

`shellcheck` is required. `scripts/lint-shell.sh` runs it at warning severity
over every `.sh` file. `scripts/check.sh`, `scripts/ci.sh`,
`scripts/internal/precommit.sh`, and the CI `lint` job all call that
script. Never call raw `shellcheck` in a gate.

Other required tools: see [Shell Authoring](../lode/infrastructure/shell-authoring.md).

## Core Workflow

| Script                           | Purpose                                                                                              | Key flags                                                             |
| -------------------------------- | ---------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------- |
| `build.sh`                       | Build the solution or a specific project                                                             | `--verbose`, `--project`, `--configuration`, `--errors`, `--warnings`, `--fix`, `--fast`, `--log` |
| `test.sh`                        | Run tests (defaults to CI category)                                                                  | `--all`, `--verbose`, `--dry-run`, `--trait`, `--framework`, `--trx-dir` |
| `test-affected.sh`               | Select and run the test classes affected by a change set                                             | `--base`, `--staged`, `--paths`, `--strict`, `--json`, `--dry-run`    |
| `tdd-track.sh`                   | Classify test failures and keep the regression ledger                                                | `register`, `analyze`, `report`, `close`, `--trx`, `--dry-run`      |
| `tdd-track-test.sh`              | Test the TDD tracker in fixture repos with synthetic TRX                                             | none                                                                  |
| `analyzer-release-check-test.sh` | Test the analyzer release check and version bump in throwaway git repos                              | none                                                                  |
| `format.sh`                      | Run dotnet format                                                                                    | `--check`, `--changed`                                               |
| `check.sh`                       | Verify format, build, tests, and gates. `--all` adds package tests, the CI script suites, and the coverage floors. `--ship` runs the gates the change set needs. A green run is stamped and reused until a file changes. A Lode or plans edit reuses the build, format, dogfood, and test results. The build runs first, and a failed gate prints its output tail. One run at a time. | `--all`, `--ship`, `--no-build-test`, `--no-format`, `--no-reuse`, `--json` |
| `ci.sh`                          | Full CI pipeline: shell lint, shipping tests, package tests, format, build, test                     | `--human`, `--json`, `--skip-format`, `--skip-build`, `--skip-test`   |
| `podman.sh`                      | Podman build/run/test/stop/clean                                                                     | `--no-cache`                                                          |
| `verify-and-ship.sh`             | Ship the branch as one squashed commit (format, bump, check, squash, scan, commit, push). The bump runs only on an analyzer change. | `--message`/`-m` (required), `--no-version-bump`, `--skip-tests`, `--perf`, `--replay`, `--json` |
| `perf-gate.sh`                   | Build and run the analyzer package benchmark, then compare allocation and time against the committed baseline | `--update`, `--runner container\|host`, `--compare-only`, `--runs N`, `--results DIR`, `--baseline FILE`, `--json` |
| `log.sh`                         | Print recent commits as `<short> <subject>`, or as structured JSON                                   | `--n`, `--range`, `--path`, `--since`, `--author`, `--json`           |
| `pr-body.sh`                     | Write the PR body skeleton, or check a filled body with `--validate FILE`                            | `--base`, `--output`, `--json`, `--self-test`, `--validate`           |
| `verify-and-ship-test.sh`        | Test the ship script in temporary fixture repos with fake gates and a local bare remote              | none                                                                  |
| `gate-plan-test.sh`              | Test the change-set gate classifier in temporary git repos                                          | none                                                                  |
| `integrity-guard-test.sh`        | Test the change integrity guard in temporary git repos                                              | none                                                                  |
| `suppression-scan-test.sh`       | Test the src/ suppression gate in temporary git repos                                               | none                                                                  |
| `sweep-sources-test.sh`          | Test the sweep-sources ledger script in temporary fixture directories                               | none                                                                  |
| `ratchet-gates-test.sh`          | Test the allowlist ratchet gates (fixer strict, fixer decline, CI category) in temporary git repos  | none                                                                  |
| `loop-test.sh`                   | Test loop.sh wait modes against child processes and a fixture repository                       | none                                                                  |
| `readme-audit-test.sh`           | Test the README audit and its --fix pass in a throwaway repository fixture                       | none                                                                  |
| `tool-self-tests.sh`             | Run the file-based tool self-tests, property tests, and script fixture suites                    | none                                                                  |
| `fix-replay.sh`                  | Require a fix(analyzers) test that fails on the source before the fix, in a scratch worktree        | `--commit`, `--message`, `--force`, `--keep`, `--json`                |
| `failure-class-report.sh`        | Count fix commits per Failure-Class trailer and rule ID, and flag the third occurrence              | `--since`, `--threshold`, `--json`                                    |

## Package Verification

| Script                        | Purpose                                                                   |
| ----------------------------- | ------------------------------------------------------------------------- |
| `analyzer-metadata-check.sh`  | Compare rule category and severity with the release rows (`--json`, `--self-test`) |
| `analyzer-package-inspect.sh` | Inspect a NuGet analyzer package: metadata, assets, and rule IDs          |
| `analyzer-package-test.sh`    | Test pack-time guidance with MSBuild fixtures and local package consumers |
| `dogfood-analyzers.sh`        | Stage the last published analyzer package so the analyzer projects analyze themselves |
| `package-align.sh`            | Check or fix .NET package train version drift in Directory.Packages.props (`--dry-run`, `--json`) |

## Git & Status

| Script             | Purpose                                                                 | Key flags                                                                               |
| ------------------ | ----------------------------------------------------------------------- | --------------------------------------------------------------------------------------- |
| `status.sh`        | Git status with structured output                                       | `--json`, `--files`, `--cs-only`, `--classify`, `--history`                             |
| `diff.sh`          | Diff summary                                                            | `--json`, `--files`, `--staged`, `--full`, `--commits N`, `--days N`, `--max-lines [N]` (reports substantive, mechanical, and lode/plans lines) |
| `branch.sh`        | Branch info vs base                                                     | `--json`, `--human`, `--base`, `--files`                                                |
| `assert.sh`        | Fail-fast pre-commit gates                                              | `--build-pass`, `--clean-working-tree`, `--test-pass`, `--plan-complete`, `--json`      |
| `git-forensics.sh` | Git history forensics (churn, contributors, bugs, velocity, firefights) | `--since`, `--top`, `--json`                                                            |

## Utilities

| Script                 | Purpose                                                       |
| ---------------------- | ------------------------------------------------------------- |
| `ts.sh`                | ISO 8601 timestamp; optionally updates a file                 |
| `help.sh`              | List all scripts with descriptions                            |
| `context.sh`           | Combines status + diff + plans in one call                    |
| `loop.sh`              | Poll until a condition, command, PID exit, or process exit with timeout (`--pid`, `--process`, `--log`, `--json`) |
| `candidate-register.sh`| Search or append rows in the analyzer candidate register (`search`, `add`, `--dry-run`, `--json`) |
| `update.sh`            | Check or update outdated NuGet packages                       |
| `dep-check.sh`         | Check NuGet dependencies for outdated and vulnerable packages |
| `gh-actions-update.sh` | Check GitHub Actions for outdated versions                    |
| `lint-yaml.sh`         | Validate YAML syntax                                          |
| `lint-shell.sh`        | Lint shell scripts with shellcheck                            |
| `comment-scan.sh`      | Ban non-doc comments in src/, trailing comments too           |
| `clone-scan.sh`        | Fail on a method body that repeats under a rename (baseline)  |
| `prose-gate.sh`        | Gate the instruction tier for prose style                     |
| `hook-test.sh`         | Test every hook with a payload fixture (--json)               |
| `permission-parity.sh` | Compare deny and ask tiers across all three harness configs (--json) |
| `harness-parity.sh`    | Check instruction, MCP, skill, and launcher parity across all three harnesses |
| `sdk-version.sh`       | Read SDK version from global.json                             |
| `build-budget.sh`      | Per-session build cycle budget enforcer                       |
| `format-invalidate.sh` | List .cs files modified by last format run                    |
| `site.sh`              | Build and check the E128.Analyzers documentation site         |

## Lode & Plans

| Script                   | Purpose                                                                          |
| ------------------------ | -------------------------------------------------------------------------------- |
| `lode-ts.sh`             | Update timestamps on lode files                                                  |
| `lode-summary.sh`        | Find and display lode content by section                                         |
| `lode-guard.sh`          | Lode file size guard: check line count before appending                          |
| `lode-check.sh`          | Run the style lint and the size guard over lode files                            |
| `lode-gate.sh`           | Gate: changed-file size guard, timestamp lines, and lode-map reachability        |
| `sweep-sources.sh`       | Review source URLs: `check`, `seen URL...`, and `hosts`                         |
| `task.sh`                | Task management: check/next/progress                                             |
| `dotnet-reference.sh`    | Launch claude via the Ollama backend (default deepseek-v4.1-flash:1214-cloud)    |
| `dotnet-reference-go.sh` | Launch claude against the opencode Go endpoint. Reads `oc_sk_` from the Keychain |
| `dotnet-reference-oc.sh` | Launch opencode. `run`/`mini` take `--model`. The TUI uses `opencode.json`. Exits 1 on a missing instruction source |
| `dotnet-reference-codex.sh` | Launch codex via Ollama with the Lode prompt and core rules injected        |

## Code Navigation & Analysis

| Script               | Purpose                                                        | Key flags                                                        |
| -------------------- | -------------------------------------------------------------- | ---------------------------------------------------------------- |
| `find.sh`            | Deterministic symbol lookup (class/method/callers/refs/file)   | `--class`, `--method`, `--callers`, `--refs`, `--file`, `--json` |
| `file-outline.sh`    | File structure outline with line ranges for targeted reading   | `--json`, `--method`, `--section`                                |
| `code-read.sh`       | Extract method/class/section or line ranges by name            | `--method`, `--class`, `--section`, `--line`/`--range`, `--json` |
| `deps.sh`            | Type dependency graph (callers, callees, interfaces)           | `--callers`, `--callees`, `--interfaces`, `--json`               |
| `pkg-path.sh`        | Resolve a NuGet package's ref and lib dirs                     | `--version`, `--ref`, `--lib`, `--json`                          |

## Coverage & Analysis

| Script                 | Purpose                                                                         |
| ---------------------- | ------------------------------------------------------------------------------- |
| `analyzer-context.sh`  | Analyzer project context: version, rules, fix providers, and public API surface |
| `analyzer-stats.sh`    | Analyzer rule and source file statistics                                        |
| `rule-count.sh`        | Root analyzer policy counts per package. `--check` fails when an off-by-default rule resolves to off or an analyzer assembly fails to load (--json, --check, --release, --self-test) |
| `catalog-stats.sh`     | Inventory all agents and skills with frontmatter fields, description lengths, and line counts |
| `codebase-stats.sh`    | Codebase file and LOC statistics by project                                     |
| `solution-inventory.sh`| Solution file, projects (path/kind/packable flag), and README inventory         |
| `deps-graph.sh`        | CPM inventory: PackageVersion pins, direct PackageReference, ProjectReference edges (--orphans, --json) |
| `suppression-scan.sh`  | Scan src + tests for analyzer suppressions. `--check` gates src/ against `suppression-baseline.txt` (--json) |
| `nuget-heat-map.sh`    | NuGet dependency heat map: classify packages and map cross-project sharing (--json) |
| `runtime-matrix.sh`    | Runtime pinning matrix: SDK pin, per-project target frameworks, Docker base images (--json) |
| `diagnostics.sh`       | Parse .NET build diagnostics into structured records (--group, --code ID, --diff OLD NEW, --json) |
| `readme-table-diff.sh` | Detect drift between a README table and its source of truth                      |
| `coverage.sh`          | Run tests with in-process MTP coverage and build an HTML report (`--gate-only` enforces the CI floors and changed-file branch floors without the report, with `--base REF`) |
| `coverage-areas.sh`    | Report Cobertura coverage by feature area, with line, branch, assembly, and changed-file branch gates |
| `session-health.sh`    | Session analytics: error trends, tool counts, bash commands                     |
| `session-mine.sh`      | Mine Claude Code session transcripts for repeated patterns                      |


## Internal Scripts

These are invoked by skills and agents only — not intended for direct use:

| Script                               | Purpose                                                                                    |
| ------------------------------------ | ------------------------------------------------------------------------------------------ |
| `internal/analyzer-release-check.sh` | Validate analyzer release files (Unshipped/Shipped) against source DiagnosticId constants |
| `internal/analyzer-promote.sh`       | Move Unshipped rule rows into a new Shipped release section                                |
| `internal/commit.sh`                 | Commit helper: blocks email addresses, Claude Code attribution, a fix commit with no `Failure-Class` trailer, and a staged tree that no green check stamp covers (`--skip-tests`, `--skip-precommit`, `--amend`) |
| `internal/ci-category-guard.sh`      | Fail on a non-CI test category the allowlist does not name, or a CI run below its test-count floor (`--trx`, `--write-floor`, `--json`) |
| `internal/roslyn-band-check.sh`      | Fail when a `Microsoft.CodeAnalysis*` pin leaves its Roslyn folder band or passes the SDK compiler (`--self-test`) |
| `internal/commit-identity-check.sh`  | Fail when a commit author or committer on `main` or an `origin/*` ref is not an approved identity (`--self-test`)         |
| `internal/cr-diff-deliver.sh`        | Decide code-review diff delivery mode by size: inline (≤30KB), write (30-40KB), or split (>40KB) |
| `internal/dogfood-check.sh`          | Fail when self-dogfood reports a finding outside `tools/dogfood-analyzers/baseline.txt` (`--update`) |
| `internal/fixer-decline-coverage.sh` | Fail when a code fixer has no decline test bound to it and no allowlist entry, or the allowlist grew (`--json`, `--self-test`) |
| `internal/fixer-strict-warnings.sh`  | Fail when a test that runs a fixer omits `StrictWarnings` and has no allowlist entry, or the allowlist grew (`--json`) |
| `internal/fixer-await-guard.sh`      | Fail a fixer that inserts `await` without `CanAwaitAt` or `IsAwaitBlockedAt` (`--json`, `--self-test`) |
| `internal/gate-plan.sh`              | Classify a change set into the check gates it needs (`--base`, `--json`, `--list`)         |
| `internal/integrity-guard.sh`        | Block deleted tests, protected-file deletion, severity weakening, workflow gate removal, and deny-rule removal |
| `internal/severity-reason-check.sh`  | Fail when `severity = none` has no written reason (`--json`, `--self-test`)                   |
| `internal/cr-target.sh`              | Resolve a code-review target to base, changed files, and the reviewers to run              |
| `internal/mechanical-diff.sh`        | Classify each changed file in the working diff as MECHANICAL (namespace rename) or SUBSTANTIVE |
| `internal/opencode-agents.sh`        | Sync (`sync`) or verify (`check`) the `agents/` definitions in the opencode v2 mirror (`.opencode/agents/` + `.opencode/agent-assets/`) |
| `internal/codex-agents.sh`           | Sync (`sync`) or verify (`check`) the `agents/` definitions in the Codex custom agent mirror (`.codex/agents/`) |
| `internal/overlap-detect.sh`         | Detect trigger-phrase overlap between agents and skills                                    |
| `internal/plan-close.sh`             | Verify tasks complete, then remove plan dir                                                |
| `internal/plan-context.sh`           | List active plans, roadmap items, or details                                               |
| `internal/plan-gate.sh`              | Phase gate prerequisite verification                                                       |
| `internal/plan-path.sh`              | Resolve a plan's canonical path by partial name                                            |
| `internal/port-rule.sh`              | Scaffold an E128 analyzer, code fixer, tests, port record, and release row                 |
| `internal/precommit.sh`              | Shell lint, PII and secret scan, the analyzer release gate, and the change integrity guard on staged files |
| `internal/readme-audit.sh`           | Compare README claims (version, SDK, project table, generated tables) with their source. `--fix` applies line-level findings |
| `internal/review-findings.sh`        | Locate the latest review plan and parse its checklist findings, grouped by file with severity |
| `internal/renumber-rule.sh`          | Renumber an unshipped E128 rule ID across tracked files and rename a file that carries it (`--dry-run`) |
| `internal/rule-fixtures.sh`          | Extract C# code fences from a rule document into fixture files                              |
| `internal/settings-gap.sh`           | Diff catalog commands against settings.json allow-list; classify gaps by safety tier       |
| `internal/stage.sh`                  | Stage modified + new files, excluding secrets                                              |
| `internal/stale-plans.sh`            | List plan directories older than N days with no recent modifications                       |
| `internal/version-bump.sh`           | Set \<Version\> from the merge base or `--base REF` and change type (auto, patch, minor, major) and sync the package README install version |
