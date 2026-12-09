---
name: ai-sdlc-readier
description: >
  Configure a .NET repository for AI-assisted development. Adds analyzers,
  ReferenceTrimmer, NuGet policy, architecture tests, and agent guidance. Reviews
  state machines, invariants, unsafe code, pipelines, and Dockerfiles. Runs an
  eight-area hardening audit with a prioritized roadmap. Verifies the build and
  tests, then writes a local report. Leaves changes uncommitted.
  Works on any trusted SDK-style C# repository with a clean tree.
  Triggers on: ai sdlc readier, repository readiness, sdlc readiness, harden repo,
  set up analyzers, analyzer policy setup, architecture test setup, prepare repo
  for agents, repository setup.
argument-hint: "[repository-root]"
allowed-tools: Read, Glob, Grep, Bash, Edit, Write, Agent, AskUserQuestion
---

# AI SDLC Readier

This skill configures repository-local tooling and verifies the build and tests. It uses
native tools: `git`, `dotnet`, `gh`, the file editor, and the shell. It runs no setup
script and no evaluation suite.

The skill creates a setup branch and checks the baseline. It reports package maintenance
and configures analyzers and NuGet. It generates architecture tests and agent guidance.
It reviews state machines, invariants, unsafe code, pipelines, and Dockerfiles. It runs a
hardening audit that ranks the ways an agent could introduce a mistake. It writes a local
report.

The skill does not bulk-update packages. It leaves changes uncommitted for review. It does
not commit, push, open a pull request, or change host policy.

## Prerequisites

- Git and .NET SDK 10 or 11.
- A trusted repository with SDK-style C# projects and a clean working tree.
- `gh` is optional. It enables only the repository checks in
  [Dependencies](steps/02-dependencies.md).
- `rg` and `fd` when present. Fall back to `git grep` and `git ls-files`.
- A SHA-256 command: `shasum -a 256` on macOS, `sha256sum` on Linux, or
  `certutil -hashfile <file> SHA256` on Windows.

Builds and tests restore packages, write output, and run target code. Run the skill only
on repositories the developer trusts. Benchmarking is outside this workflow. Preserve
existing benchmark projects and guidance.

## Run Order

Run the steps in order. Each step file states what to do, what to preserve, and how to
read the result.

0. Create the results folder with `mktemp -d` in the session scratchpad, outside the
   target. If no scratchpad exists, ask the developer for one. Create `<results>/tmp` for
   temporary files and the working `manifest.json`. Tell the developer the path.
1. [Foundation](steps/01-foundation.md): command contract, setup branch, baseline check,
   legacy setup markers.
2. [Dependencies](steps/02-dependencies.md): package maintenance, ReferenceTrimmer,
   NuGet hardening.
3. [Analyzers](steps/03-analyzers.md): SDK policy, Meziantou, existing code fixes.
4. [Architecture Tests](steps/04-architecture-tests.md).
5. [Integrated Guidance](steps/05-guidance.md).
6. [Code Review](steps/06-code-review.md): state machines, invariants, unsafe code.
7. [Hardening Audit](steps/07-hardening-audit.md): eight-area defect-prevention study and
   a prioritized roadmap.
8. [Environment](steps/08-environment.md): props cleanup, pipeline images, Dockerfile
   cache.
9. [Wrap-Up](steps/09-wrap-up.md): Lode audit, ignore entries, final verification.
10. [Report](references/report.md).
11. Leave changes uncommitted on the setup branch. Tell the developer to review the diff
    and commit it.

Before each step, tell the developer what will run. After each step, report the outcome,
findings, and next step. Relay progress during long operations. On failure or pause,
record the outcome and remaining steps in the working manifest. Give the developer the
path and preserve the tree.

File edits stay in the working tree between steps. That is expected. Do not stage,
commit, reset, or clean the tree to make a step pass. Do not change the repository to
make a check pass without developer direction.

## Working Rules

These rules apply to every step.

- **Check before you write.** Read each file before changing it. A rerun with unchanged
  inputs makes no further change and no duplicate.
- **Preserve manual edits.** Never overwrite an edited file or block. Integrate only
  missing guidance into the active instruction file. Treat equivalent guidance as
  satisfied. Report a conflict instead of rewriting it.
- **Preserve formatting.** Match line endings, byte order mark, indentation, and ordering.
  Add no byte order mark to a file that has none.
- **Protect repository inputs.** Copy each configuration, project, solution, or
  test-settings file to `<results>/tmp/input-snapshots/<step>/<repository-path>` before a
  step reads or changes it. Record its hash. Inspect diffs after each command that edits
  a structured file. Restore a generator edit from the verified snapshot when it changes
  unrelated formatting, make the smallest targeted edit, and validate the result. Rerun
  affected checks after each restoration. Never use a broad reset to hide changes.
- **Edit in place.** Change existing props, project files, and NuGet configuration in
  place. Create a file only when a step says so.
- **Limit writes.** Write repository-local files on the setup branch. Keep setup
  temporary files and the results folder in the scratchpad. Do not install a tool
  globally or change machine-level NuGet configuration, user secrets, or home-level
  configuration.
- **Keep the index unchanged.** Do not stage or unstage setup output. After each writing
  step, confirm `git diff --cached --quiet` succeeds. If a command stages content, stop,
  record the staged paths, and preserve the index.
- **Never weaken a gate.** Dependencies preauthorizes evidence-backed ReferenceTrimmer
  runtime exceptions. Analyzers preauthorizes the ConfigureAwait exclusion. Record both
  under `authorized_suppressions`. All other exceptions need approval. Do not add a
  `#pragma warning disable`, lower a severity, skip a test, or add `WarningsNotAsErrors`
  to turn a check green. Fix the finding. If you cannot, ask first and record the
  approval.
- **Distinguish evidence.** Report measured results, unmeasured evidence, deferred work,
  and passed checks separately. A passed check never replaces missing evidence.
- **Disclose possible product bugs.** Record each bug in the step `findings` in the
  Product Bug Summary format. Keep suspicions separate from reproduced failures. A
  suspected bug does not stop setup. A failed required check does.
- **Keep commands bounded.** Give long commands a timeout. Use
  `-nodeReuse:false -p:UseSharedCompilation=false` for direct `dotnet build`. Report a
  timeout as a failure.
- **Preserve processes with uncertain ownership.** Compare process snapshots around
  commands that can leave workers. Stop a process only with parent or other evidence
  that attributes it to this run. Report uncertain processes and leave them running.
- **Revalidate revision changes.** Foundation authorizes the first branch creation. Any
  other commit-SHA change needs developer authorization. If the SHA changes unexpectedly,
  stop and preserve the tree. After an authorized change, keep original records in the
  step `history`, record both revisions, and mark earlier evidence stale. Rerun baseline
  commands against the resulting tree with before-and-after snapshots. Label the run as
  revalidation, not a clean baseline. Revalidate affected steps before their results
  support the new revision.
- **Revalidate post-report edits.** The report and manifest must describe the final tree.
  If a file changes after Report, mark affected evidence stale, rerun the affected checks,
  and regenerate both outputs.
- **Use parallel agents when work divides cleanly.** Use up to five agents for
  independent workstreams. Keep scopes distinct. Prohibit writes, network requests, Git
  changes, builds, and tests unless the step allows them. Verify each conclusion
  yourself.
- **Own delegated work.** Run setup commands and apply non-Lode edits yourself. You can
  delegate Lode claim audits with write access limited to verified corrections under
  `<target>/lode/`. Forbid delegate writes outside that folder, network requests, Git
  changes, builds, and tests. Compare Lode file inventories and hashes before and after
  delegation. Review each delegated edit against source, and sample one unchanged claim
  per audited file.

## Repository Command Contract

Read active repository instructions, hooks, build targets, and documented build and test
entry points before the setup branch. Use required wrappers. Do not retry a blocked
command or bypass a permission.

Inspect first-build Git configuration effects. Compare `git rev-parse --git-dir` with
`--git-common-dir`. If the build can mutate shared worktree configuration, stop before
switching branches and ask the developer to rerun in an isolated clone. Do not clone or
change the target yourself.

After Baseline Check selects the target and runner, finalize exact commands,
configurations, filters, excluded categories, timeouts, and node-reuse and
shared-compilation safeguards. Verify evaluated properties. Environment variables do not
override unconditional MSBuild properties. Record unmet wrapper safeguards.

Snapshot build-server PIDs, parent PIDs, and executable names before the first build,
without command-line secrets. Snapshot the local Git configuration hash, setting names,
and `core.hooksPath`. Redact credentials.

Use documented local test scope. Exclude tests the repository forbids locally. Ask when
the scope needs live services, containers, credentials, or an ambiguous decision. A
running Docker daemon does not establish test scope. Defer a suite with no documented
local command and record the missing guidance. Reuse the selected scope and
configuration for later checks. Run architecture and setup-added tests explicitly when
the baseline filter excludes them. A filtered pass proves only the selected scope passed.

Commands in the step files are defaults. They are not permission to bypass a wrapper.

## Scope Limits

- The skill supports SDK-style C# projects only.
- It preserves every declared target framework.
- It adds no test framework and no benchmark.
- It makes only supported local edits to Dockerfiles, ignore files, and confirmed
  ephemeral hosted Linux pipeline jobs.
- Hosted runs, external template edits, CI gate adoption, and broader supply-chain review
  need separate authorization.
- It leaves the tree uncommitted.
