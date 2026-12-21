# Shipping
*Updated: 2026-12-21T18:19:04Z*

`scripts/verify-and-ship.sh` ships the current feature branch as one squashed commit. It formats, bumps the version when the change touches analyzer source, runs the check for the changed paths, squashes, scans, commits, and pushes. The script runs only when an operator asks for it, because it commits and pushes. The `/yeet` skill calls it after its judgment steps.

## Contract

```bash
scripts/verify-and-ship.sh --message MSG [--no-version-bump] [--skip-tests] [--perf] [--json]
```

| Option              | Effect                                             |
| ------------------- | -------------------------------------------------- |
| `--message`, `-m`   | Sets the commit message. The option is required.   |
| `--no-version-bump` | Skips `scripts/internal/version-bump.sh`.          |
| `--skip-tests`      | Skips the build and test half of the check.        |
| `--perf`            | Runs `scripts/perf-gate.sh` before staging.        |
| `--json`            | Prints one JSON object and hides the step output.  |

The message must hold no email address. The script rejects every address, including a reserved placeholder such as `user@example.com`.

The script has no squash option. Every run squashes the unpushed commits. An unknown flag, including the removed `--squash`, exits with an error before any step runs.

## Pipeline

```mermaid
flowchart TD
    A[Validate] --> P[gate-plan.sh]
    P --> B[format.sh --changed]
    B --> C[version-bump.sh on an analyzer change]
    C --> R[rule-count.sh --check and --write on drift]
    R --> D[check.sh --ship]
    D --> Q[perf-gate.sh with --perf]
    Q --> E[stage.sh --include-new]
    E --> F[Squash unpushed commits]
    F --> G[commit.sh with precommit scan]
    G --> H[git push -u origin BRANCH]
```

The diagram shows the plan step and the pipeline steps after validation. The rule-count sync sits between the bump and the check and does not shift the numbering. The performance gate step runs only with `--perf`, and the script reports it as skipped otherwise. Each step runs only when the step before it succeeds.

1. Format the changed files.
2. Bump the version when `gate-plan.sh` reports `version_bump=true`. The bump comes before the check, so the check verifies the final file contents. After the bump, run `scripts/rule-count.sh --check`, and run `--write` when the generated snapshot is stale. The snapshot table carries the package version, so a bump makes it stale. The check step adds no diff when the snapshot is current.
3. Run `scripts/check.sh --ship`. The check includes the format check. The script never passes `--no-format`. The check runs the gates that the change set needs, as [Gate Plan](#gate-plan) describes. CI runs every gate directly, so a gate outside the ship set still runs after the push. `--skip-tests` adds `--no-build-test`, which drops the build and the test gate from any change set.
4. Run `scripts/perf-gate.sh` when `--perf` is set. A regression stops the run before staging. See [performance-gate.md](performance-gate.md).
5. Stage every change, including new files.
6. Squash the unpushed commits with a soft reset.
7. Run `scripts/internal/commit.sh --checked`. It runs the precommit scan over the whole squashed index, then commits. The scan therefore sees the contents of every earlier unpushed commit. The script rejects an email address or a Claude Code mention in the message. It adds no attribution trailer. The ship passes `--checked` because step 3 verified the same tree.
8. Push the branch.

## Pull Request Body

`scripts/pr-body.sh` writes the pull request body skeleton after the push. The `/yeet` skill calls it before `gh pr create`. The builder writes six sections, groups the changed files by area, and lists the gate plan. The agent fills the judgment sections. The contract lives in [Agent Workflow Scripts](agent-workflow-scripts.md).

## Gate Plan

`scripts/internal/gate-plan.sh` turns a change set into the gate list for one ship. The change set runs from the merge base with the default branch to the working tree. It covers unpushed commits, staged edits, unstaged edits, and untracked files. `--base REF` names a different comparison point.

The plan always starts with the floor. It holds `format`, `commit-identity`, and `integrity`. A path prefix adds its gate.

- `scripts/*.sh` adds `shell`.
- `src/*` adds `comment-scan` and `build-release`.
- `AGENTS.md`, `CLAUDE.md`, `.claude/rules/*`, and `prompts/*` add `prose`.
- `README.md` and `src/E128.Analyzers/*` add `readme-diff`.
- `.claude/agents/*`, `.claude/skills/*`, `.opencode/*`, `.codex/*`, `.agents/*`, and `opencode.json` add `opencode-mirror` and `codex-mirror`.
- `src/E128.Analyzers/*` adds `severity-reason`, `severity-reason-test`, `analyzer-release`, `rule-count`, `analyzer-metadata-test`, and `release-metadata`.
- `.editorconfig` and `.globalconfig` add `severity-reason` and `severity-reason-test`.
- `src/E128.Analyzers.CodeFixers/*` and `tests/E128.Analyzers.Tests/*` add `fixer-decline`, `fixer-strict`, `fixer-await`, and `fixer-await-test`.
- `tests/*`, a project file, a targets file, a solution file, or `global.json` adds `build-release`.

A path under `src/`, `tests/`, or a project, props, targets, solution, `global.json`, or `nuget.config` file adds `build` and `test`. A docs or script change compiles no C# code, so it runs neither. An empty change set runs the floor plus `build` and `test`, because nothing else proves the tree compiles.

The ship and a bare check run the test gate with `scripts/test.sh`. Only `--all` runs `scripts/coverage.sh`, and CI owns the coverage floor.

`scripts/check.sh` writes the change-set hash and the gates that passed to `.claude/tmp/check-pass` after a green run. A later run on the same tree reuses the stamp in under a second, so a check during development is not repeated by the ship. An edit changes the hash and forces a full run, and `--no-reuse` forces one on request. A stamp from `--all` satisfies a later ship, because it holds the coverage run. A ship stamp never satisfies `--all`.

`lib.sh` computes the hash with `change_set_hash`. The function builds a tree from a temporary index, so the hash does not depend on the staging state. A green check before `stage.sh` therefore stays valid after it.

`scripts/internal/commit.sh` refuses a commit when no green check covers the tree. It compares the stamp hash with `change_set_hash` before it commits. A commit made outside the ship must run `scripts/check.sh --ship` first. The `--checked` flag skips the comparison, and only the ship passes it. The `--amend` flag replaces the current commit and runs the same guards.

The ship set leaves out `runtime-matrix`, `lint-yaml`, `hook-test`, `permission-parity`, `harness-parity`, `coverage-fixtures`, `package-tests`, `dogfood`, and the fixture suites `verify-and-ship-test`, `analyzer-release-check-test`, `tdd-track-test`, and `gate-plan-test`. CI runs each of them on every push to main. `scripts/check.sh --all` still runs the full superset for a manual preflight.

## Version Inference

`scripts/internal/version-bump.sh` picks the bump level from the commit subjects that exist before the squash, the release-note rows, and the changed files since the merge base. The ship script passes the final message with `--message`. The bump script treats it as one more commit, so a `feat:` or breaking marker in the final message raises the bump level. Use `--no-version-bump` to skip the bump. Pass `--base REF` after a merge, where the merge base with main is HEAD itself. The CI gate names the exact command in its failure message.

The CI job installs the SDK from `global.json` before the version gate. The gate runs the semver tool with `dotnet run`, so a runner image with an older SDK patch fails the tool. The gate then reports the tool error, not a bad version. A patch bump of the SDK pin can break this gate on the next push.

The ship script bumps `E128.Analyzers` only. The bump script computes the target from the version on the merge base, so a repeat run gives the same version. The ship script runs the bump only when `gate-plan.sh` reports `version_bump=true`, which needs a changed file under `src/E128.Analyzers/`. A change to the analyzer README alone skips the bump. Package metadata counts as a source change.

## Validation

Validation runs before any step changes the repository. A failed validation exits nonzero and leaves the files, the history, and the remote as they were.

| Condition                                                   | Result              |
| ----------------------------------------------------------- | ------------------- |
| No message, or any email address in the message             | Exit with an error. |
| Detached HEAD                                               | Exit with an error. |
| Branch is the default branch or `main`                      | Exit with an error. |
| `origin/<default>` does not exist                           | Exit with an error. |
| Upstream remote is not `origin`                             | Exit with an error. |
| Upstream branch is not `refs/heads/<branch>`                | Exit with an error. |
| Upstream is configured but does not resolve                 | Exit with an error. |
| Upstream tip is not an ancestor of `HEAD` (diverged branch) | Exit with an error. |
| `origin/<branch>` exists but the branch has no upstream     | Exit with an error. |
| Branch shares no history with `origin/<default>`            | Exit with an error. |
| `HEAD` equals the squash base and the working tree is clean | Exit with an error. |

The upstream rule rejects a branch that tracks `origin/main`, a branch that tracks another remote, and a branch that tracks a local branch. The rule applies even when `origin/<branch>` exists.

The default branch is the target of `refs/remotes/origin/HEAD`. The script falls back to `main` when that ref is missing.

## Squash Rule

The script folds only commits that no remote has seen. It never rewrites a pushed commit and never force-pushes.

- **Upstream exists:** the squash base is the upstream tip. The script runs `git reset --soft` to that commit. The new commit sits on top of the pushed history, so the push is a fast-forward.
- **No upstream:** the squash base is the merge base with `origin/<default>`. The branch has never been pushed, so the rewrite is local.

The soft reset keeps the index and the working tree.

## Failure Behavior

- A failing format, bump, check, or stage step stops the run. The step output goes to standard error. No later step runs and nothing is pushed.
- A failing precommit scan or commit restores `HEAD` to its value before the squash with `git reset --soft`. The staged changes stay staged. Nothing is pushed.
- A failing push keeps the squashed commit on the branch. The script prints the original `HEAD` and the command `git reset --soft <original HEAD>`, which restores the original commits. The remote result can be unknown after a failed push, so run `git fetch origin` and compare `origin/<branch>` before you retry.

## Tests

`scripts/verify-and-ship-test.sh` runs the script in temporary git repositories under `.claude/tmp/`. Each repository has a local bare remote. Fake `format`, `check`, `rule-count`, `version-bump`, `gate-plan`, `perf-gate`, and `precommit` scripts log each call. The real `lib.sh`, `stage.sh`, and `commit.sh` run unchanged. Three cases swap in the real `precommit.sh` and copy `integrity-guard.sh` beside it. One of them stages an analyzer source change without a bump and expects the release gate to block it. Four cases swap in the real `version-bump.sh` to check that the final message sets the bump level. The fake gate plan reports `version_bump=true` unless a case sets `VAS_NO_BUMP=1`.

`scripts/gate-plan-test.sh` runs the classifier in temporary git repositories. The cases cover each path family, an untracked file, a clean tree, an explicit base, and the JSON and list output.

`scripts/integrity-guard-test.sh` runs the guard in temporary git repositories. The cases cover a deleted test, a moved test, and a removed test attribute. They also cover a protected deletion, a severity change, a workflow change, a deny-rule change, both modes, and the JSON output. See [Change Integrity Guard](integrity-guard.md).

`scripts/test-affected.sh --self-test` and `scripts/pr-body.sh --self-test` run the in-memory fixtures for the two agent workflow tools. `scripts/check.sh` and the CI lint job run both. See [Agent Workflow Scripts](agent-workflow-scripts.md).

The suite takes about a minute. `scripts/ci.sh` and the CI `lint` job always run it. `scripts/check.sh --all` always runs it, so a change that breaks the suite fails locally before the push.

```bash
scripts/verify-and-ship-test.sh
```

The output ends with `tests=N passed=N failed=N assertions=N`. The exit code is nonzero when any case fails. The tests never touch this repository, its history, or the network.

The cases cover these behaviors:

- Rejection of the default branch, a detached HEAD, and a missing base.
- Rejection of a diverged, unresolvable, or missing upstream.
- Rejection of an upstream on the default branch, on another remote, or on a local branch.
- Rejection of a missing message, an email in the message, and a placeholder email in the message.
- Rejection of the removed `--squash` flag and of a branch with nothing to ship.
- Short-circuit on a format, bump, check, or precommit failure.
- History restore after a failed commit.
- A commit with no green check is blocked. A commit with a matching stamp passes.
- The real precommit scan blocks an email address or a home path that sits in an earlier unpushed commit. The test builds each value at run time, so the test file holds neither.
- The real precommit scan blocks a staged analyzer source change with no version bump, and passes the same staged change with a bump.
- A stale rule-count snapshot is regenerated inside the ship pipeline and lands in the commit. A failing snapshot check stops the run before any history change.
- A rejected push keeps the commit and prints the original `HEAD` with the restore command.
- One squashed commit over an existing upstream, with the old pushed tip kept as the parent and the scan seeing every unpushed file.
- One squashed commit on a first push.
- The gate order: format, bump, rule-count, check, perf-gate with `--perf`, precommit. The check runs after the bump and keeps the format step.
- The `--perf` option runs the performance gate before staging, and a failing gate stops the ship.
- The `--no-version-bump` option, and the automatic skip when the change set holds no analyzer source.
- The `--json` option.
- The `--skip-tests` option drops the build and test gate and keeps the document gates.
