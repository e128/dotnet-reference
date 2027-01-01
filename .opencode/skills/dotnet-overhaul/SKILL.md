---
name: dotnet-overhaul
version: "0.9"
description: >
  Opinionated .NET code overhaul loop. Establishes a test baseline, modernizes language usage,
  fixes cross-cutting design issues, runs performance, concurrency, and security reviews, and
  verifies all CI tests pass. Presents severity-rated findings for user-directed action at each step.
  Review conventions.md before first use, preferences are configurable.
  Use iteratively for initial large overhauls, then periodically to catch drift.
  Triggers on: code overhaul, modernize codebase, .NET modernization, overhaul loop, overhaul pass,
  fix all warnings, language modernization, primary constructors, collection expressions, overhaul solution.
argument-hint: "[solution-file or directory]"
allowed-tools: Read, Glob, Grep, Bash, Edit, Write, Agent, AskUserQuestion
---

# .NET Overhaul

> **Opinionated.** Enforces specific conventions (deny-by-default analyzers, immutability, MTP runner,
> strict code analysis). Review/edit `conventions.md` to match your project before the first run.
>
> **Iterative.** For large codebases, run in phases, approve a subset of findings per run, commit,
> run again. For maintained codebases, run periodically to catch drift.

Systematic overhaul loop combining language modernization, design review, and specialist analysis.
Steps 3-7 produce findings for user approval before any code changes. Steps 2 and 8 apply mechanical changes immediately.

**Step detail files:** When you reach a step marked `-> read steps/stepN.md`, Read that file from
`${CLAUDE_SKILL_DIR}/steps/stepN.md` before proceeding.

## Usage

```
/dotnet-overhaul [scope]
```

Scope is a solution file (`.sln`/`.slnx`) or directory. Resolution order:
1. **Solution file given** -> use directly
2. **Directory given** -> Glob for `.slnx`, then `.sln`. If one found use it. If multiple, use `AskUserQuestion` to ask which. If none, search parent directories
3. **No scope** -> treat as `.`

In-scope once solution is resolved: all `.cs` files, `.csproj` files, Dockerfiles, CI/CD workflows,
and config files (`.editorconfig`, `Directory.Build.props`, `Directory.Packages.props`, `.gitignore`,
`renovate.json`, `global.json`, `nuget.config`) at the solution root.
Test projects identified by name containing `Test`/`Tests`, referencing xUnit/NUnit/MSTest, or having `<IsTestProject>true</IsTestProject>` in their `.csproj`.

## When NOT to Use

- **Solution with >500 .cs files**: run a scoped overhaul on one project directory at a time. The agent findings tables will be unmanageably large otherwise
- **Hotfix or time-sensitive change**: this skill is for planned maintenance windows, not emergency patches
- **Single-issue fix**: if you know exactly what needs fixing, run a targeted analysis using the pattern files in `steps/` (e.g., `step7-patterns.md` for security) instead of running the full loop

## Overlap with /solution-audit

Step 2 covers everything `/solution-audit` does (build/analyzer/NuGet config, package health)
*and* fixes it. **Do not run both**, use `/solution-audit` alone only for a lightweight,
read-only config check or CI gate.

## The Overhaul Loop

Each step -> findings table -> user picks what to fix -> **Fix Cycle** -> next step.
**Never commit or push unless the user asks.**

```
┌──────────────────────────────────────────────────────────┐
│  R. Resume Check (always first — read progress journal)  │
│  0. Precondition: Detect test convention                 │
│  1. CI Test Baseline                                     │
│  2. Solution Infrastructure + Strict Analysis (mandatory)│
│  3. Modernize Language Usage        -> plan -> execute   │
│  4. Cross-Cutting Design Review     -> plan -> execute   │
│  5. Performance Review (specialist) -> plan -> execute   │
│  6. Concurrency Review (specialist) -> plan -> execute   │
│  7. Security Review                 -> plan -> execute   │
│  8. Cleanup & Organization          -> execute           │
│  9. Verify CI Tests                                      │
│ 10. Final Review (user commits/pushes when satisfied)    │
└──────────────────────────────────────────────────────────┘
```

---

## Step R: Resume Check (Always First)

Before doing anything else, check for an in-progress run:

Read `.opencode/tmp/overhauler/progress.md`. If the file exists: recover baseline from `.opencode/tmp/overhauler/baseline.md`, skip `DONE`/`SKIPPED` steps, resume from first incomplete step, include completed step summaries in Step 10. If absent: `mkdir -p .opencode/tmp/overhauler` and initialize `progress.md` (solution path, start date).

**Checkpoint after each step:** Append `- Step N ([name]): DONE — [one-line summary]` to `progress.md`.

**Uncertainty rule:** When unsure about a pattern or library behavior, use an `Explore` agent to research the question before reporting a finding.

## Portability Layers

Core path (Steps 0-10) needs only `dotnet` CLI, `Explore` agents, and `.opencode/tmp/` state:
zero external dependencies. Use these when present, else fall back:

| If present                            | Use it for                  | Else fall back to                                      |
| ------------------------------------- | --------------------------- | ------------------------------------------------------ |
| `build-validator` agent               | build + test                | `scripts/build.sh`, `scripts/test.sh`      |
| `sme-researcher` agent                | uncertainty research        | `Explore` agent                                        |
| `tdd-loop-optimizer` agent            | batch fix cycles            | sequential fixes                                       |
| `mcp__ide__getDiagnostics`            | deeper post-build diagnostics | build output only                                     |
| plan directory (≥8 findings)          | create a plan               | execute directly from `approved-step{N}.md`            |

Project-specific (optional): read `${CLAUDE_SKILL_DIR}/conventions.md` for coding standards,
analyzer inventory, severity overrides, and auto-approved fixes (absent → sensible .NET
defaults). Read `${CLAUDE_SKILL_DIR}/lessons/*.md` for known false positives and compiler edge cases.

---

## Step 0: Precondition: Detect Test Convention

Detect the test framework (xUnit/NUnit/MSTest) and category convention by grepping test projects for `Trait`, `Category`, `TestCategory` attributes. Also check `.runsettings`, `Directory.Build.props`, and CI workflow files for existing `--filter` arguments.

**Detect test runner**: check `global.json` for `"test": { "runner": "Microsoft.Testing.Platform" }`:
- **MTP detected:** Use `scripts/test.sh --trait "Category=CI"`. Never run the raw test command. The VSTest `--filter` syntax does NOT work on MTP.
- **VSTest (no MTP config):** Not supported in this repo. Flag it as a finding.
- **.NET 10 or later SDK without MTP config:** Flag as a Step 2 finding. MTP is required.

**Record the detected convention** to `.opencode/tmp/overhauler/test-convention.md`, framework,
runner, category attribute, exact filter command, and test count. Steps 1 and 9 read this file.
never re-derive the filter from memory.

- **Found:** Report and proceed. **Not found:** Use `AskUserQuestion` to ask the user to choose: add category attributes, use a different value, or run unfiltered.

---

## Step 1: CI Test Baseline

**CI tests:** Use the exact `scripts/test.sh` invocation recorded in `.opencode/tmp/overhauler/test-convention.md`.
Do not hardcode a filter: always read the convention file from Step 0.
Record: total, passed, failed, skipped, pre-existing failures.
Stop if failures: use `AskUserQuestion` to ask whether to proceed with a broken baseline.

**Persist baseline to disk immediately after recording:**
Write `.opencode/tmp/overhauler/baseline.md`:
```markdown
# Overhaul Baseline
CI Tests: X passed, Y failed, Z skipped
```
Step 9 reads this file for comparison, never rely on memory across steps.

---

## Step 2: Solution Infrastructure (Mandatory) -> read steps/step2.md

Covers: .slnx conversion, Central Package Management, strict code analysis, `.gitignore` coverage.
This step executes immediately: no findings table, no approval gate.

---

### Analysis Steps Pattern (Steps 3-7)

Steps 3-7 each follow the same cycle: launch analysis agent(s), collect findings to
`.opencode/tmp/overhauler/findings-step{N}.md`, present severity-rated findings for approval,
then run the Fix Cycle for approved items. Only domain-specific details are noted below.

## Step 3: Modernize -> read steps/step3.md

TFM & package updates (Agent 0), Dockerfile review (Agent 0b), 5 language agents (1 to 5).
**Findings ID prefixes:** `MI` (infrastructure), `M` (language)

## Step 4: Cross-Cutting Design Review -> read steps/step4.md

5 parallel `Explore` agents: error handling, logging, DI & lifetime, organization, SOLID design.
**Findings ID prefix:** `CC`

## Step 5: Performance Review -> read steps/step5.md

Explore agent with grep patterns from `steps/step5-patterns.md`.
**Findings ID prefix:** `P`

---

## Step 6: Concurrency Review -> read steps/step6.md

Explore agent with grep patterns from `steps/step6-patterns.md`.
**Findings ID prefix:** `T`

---

## Step 7: Security Review -> read steps/step7.md

Two parts: code security (patterns from `steps/step7-patterns.md`, report only) + supply chain (Actions SHA pinning, Dockerfile digest pins). Merged into one findings table.
**Findings ID prefix:** `S`

---

## Step 8: Cleanup & Organization -> read steps/step8.md

Covers: sort `Directory.Packages.props`, sort `.editorconfig` rules, review/remove stale
suppressions, verify build. Executes immediately: no approval gate.

---

## Step 9: Verify CI Tests -> read steps/step9.md

---

## Step 10: Final Review -> read steps/step10.md

---

## Fix Cycle (Steps 3-8) -> read steps/fix-cycle.md

After user approves findings: create a plan (if >=8 findings), execute approved fixes, build+test, report results.

## Self-Improvement

After each cycle, fold durable learnings back in: new modernization patterns and analyzer
fix patterns → `conventions.md`. False positives and compiler edge cases → `lessons/*.md`
(read during Step R). Add a line only when it would help most future runs. State the rule, not the incident or date.

## CLI Gotcha

`dotnet list` does **not** accept `--solution`. Use the positional argument form: `dotnet list <solution-file> package --deprecated`.

## Guidelines

- **Parallel agents**: always launch research agents in a single message
- **Do not fix without approval**: present findings table first. User picks what to fix
- **Minimal fixes**: do not refactor surrounding code. Just fix the finding
- **Always build+test**: verify after every batch of fixes
- **Acknowledge intentional patterns**: mark as INFO, not as issues
- **ConfigureAwait policy**: every ConfigureAwait rule stays at `severity = none` repo-wide. Report no missing `ConfigureAwait` call as a finding. Never enable one of these rules or change source to satisfy it
- **Ask with `AskUserQuestion`**: put each approval, choice, or scope question in a structured `AskUserQuestion` call, never inline
- **Apply conventions**: if `conventions.md` exists, follow its coding standards. If absent, match the existing code style.
