# Shipping
*Updated: 2026-12-23T17:44:40Z*

`scripts/verify-and-ship.sh` ships the current feature branch as one squashed commit. It formats, bumps the version when the change touches analyzer source, runs the check for the changed paths, squashes, scans, commits, and pushes. The script runs only when an operator asks for it, because it commits and pushes. The `/yeet` skill calls it after its judgment steps.

## Contract

```bash
scripts/verify-and-ship.sh --message MSG [--no-version-bump] [--skip-tests] [--perf] [--replay] [--json]
```

| Option              | Effect                                                         |
| ------------------- | -------------------------------------------------------------- |
| `--message`, `-m`   | Sets the commit message. The option is required.               |
| `--no-version-bump` | Skips `scripts/internal/version-bump.sh`.                      |
| `--skip-tests`      | Skips the build and test half of the check.                    |
| `--perf`            | Runs `scripts/perf-gate.sh` before staging.                    |
| `--replay`          | Runs `scripts/fix-replay.sh` after the check. See [Fix Replay](#fix-replay). |
| `--json`            | Prints one JSON object and hides the step output.              |

The message must hold no email address. The script rejects every address, including a reserved placeholder such as `user@example.com`. A `fix` message needs a `Failure-Class:` trailer, as [Commit Guard](#commit-guard) describes.

The script has no squash option. Every run squashes the unpushed commits. An unknown flag, including the removed `--squash`, exits with an error before any step runs.

## Pipeline

```mermaid
flowchart TD
    A[Validate] --> P[gate-plan.sh]
    P --> B[format.sh --changed]
    B --> C[version-bump.sh on an analyzer change]
    C --> R[rule-count.sh: regenerate a version-only drift]
    R --> D[check.sh --ship]
    D --> X[fix-replay.sh with --replay]
    X --> Q[perf-gate.sh with --perf]
    Q --> E[stage.sh --include-new]
    E --> F[Squash unpushed commits]
    F --> G[commit.sh: scan, stamp, and gate check]
    G --> H[git push -u origin BRANCH]
```

The diagram shows the plan step and the pipeline steps after validation. The rule-count sync sits between the bump and the check and does not shift the numbering. The replay step runs only with `--replay` and adds one step to the count. The performance gate step runs only with `--perf`, and the script reports it as skipped otherwise. Each step runs only when the step before it succeeds.

1. Format the changed files.
2. Bump the version when `gate-plan.sh` reports `version_bump=true`. The bump comes before the check, so the check verifies the final file contents.
3. When `scripts/rule-count.sh --check` fails, regenerate the snapshot. The ship keeps the new snapshot only when the package version is the whole drift. Any other drift, such as a changed severity, restores the old snapshot and stops the ship with the diff and the command `scripts/rule-count.sh --write`. CI therefore never checks a snapshot that the same change rewrote unseen.
4. Run `scripts/check.sh --ship`. The check includes the format check. The script never passes `--no-format`. The check runs the gates that the change set needs, as [Gate Plan](#gate-plan) describes. CI runs every gate directly, so a gate outside the ship set still runs after the push. `--skip-tests` adds `--no-build-test`, which drops the build and the test gate from any change set.
5. Run `scripts/fix-replay.sh` when `--replay` is set, and `scripts/perf-gate.sh` when `--perf` is set. A failure stops the run before staging. See [performance-gate.md](performance-gate.md).
6. Stage every change, including new files.
7. Squash the unpushed commits with a soft reset.
8. Run `scripts/internal/commit.sh`. It runs the precommit scan over the whole squashed index, verifies the check stamp, then commits. The scan therefore sees the contents of every earlier unpushed commit. It adds no attribution trailer. With `--skip-tests`, the ship passes `--skip-tests` so the commit waives the build and test gates.
9. Push the branch.

## Commit Guard

`scripts/internal/commit.sh` trusts no flag. Before it commits, it checks these claims:

- The staged tree equals the stamped tree. The commit holds exactly what the check verified, so an unstaged edit or a later edit blocks it.
- The stamp holds every gate that `gate-plan.sh --list` requires. `--skip-tests` waives only `build`, `build-release`, and `test`.
- The precommit scan covers the staged tree. `precommit.sh` stamps the scanned tree in `.claude/tmp/precommit-pass`. `--skip-precommit` reuses that scan only when the staged tree matches. Otherwise the scan runs.
- A `fix` commit carries a `Failure-Class: <class>` trailer from `scripts/internal/failure-classes.txt`. The vocabulary is closed. It holds the historical failure classes and the code fix failure modes.

The script also rejects an email address or a Claude Code mention in the message. It accepts `--checked` from older callers and verifies the same way. `--amend` replaces the current commit and runs the same guards.

`scripts/failure-class-report.sh` counts the distinct fix commits per trailer and per rule ID. A count at the threshold (default 3) prints `REPEAT`: turn the repeat into a rule, a test, or a gate.

## Fix Replay

`scripts/fix-replay.sh` proves that a `fix(analyzers)` change carries a test that fails before the fix. It builds a scratch git worktree at the source before the fix and lays the changed test files over it. Then it runs the changed test classes and requires at least one failure. A compile error inside a test file counts as red. Any other build error exits 2 as an environment fault.

- `--commit SHA` replays a commit against `SHA^`.
- `--message MSG` replays the working tree against the merge base. The ship uses this mode.
- A change that is not `fix(analyzers)` exits 0 unless you pass `--force`.

The worktree sits under `$TMPDIR/e128-fix-replay/`, outside the checkout. The SDK reads every `.globalconfig` in the ancestor directories, and two global configs that set one key cancel that key. A worktree under `.claude/tmp/` therefore builds with a broken analyzer policy. `FIX_REPLAY_DIR` overrides the location.

## Pull Request Body

`scripts/pr-body.sh` writes the pull request body skeleton after the push. The `/yeet` skill calls it before `gh pr create`. The builder writes six sections, groups the changed files by area, and lists the gate plan. The agent fills the judgment sections. The contract lives in [Agent Workflow Scripts](agent-workflow-scripts.md).

## Gate Plan

`scripts/internal/gate-plan.sh` turns a change set into the gate list for one ship. From the merge base with the default branch to the working tree, it covers unpushed commits, staged edits, unstaged edits, and untracked files. `--base REF` names a different comparison point. `verify-and-ship.sh` passes the pending base: the upstream commit when the branch has one, or the merge base before the first push. A follow-up ship therefore gates only its pending files. `check.sh` and `commit.sh` accept the same `--base REF`.

The plan always starts with the floor. It holds `format`, `commit-identity`, and `integrity`. A path prefix adds its gate.

- `scripts/*.sh` adds `shell`.
- `src/*` adds `comment-scan` and `build-release`.
- `AGENTS.md`, `CLAUDE.md`, `.claude/rules/*`, and `prompts/*` add `prose`.
- `README.md` and `src/E128.Analyzers/*` add `readme-diff`.
- `.claude/agents/*`, `.claude/skills/*`, `.opencode/*`, `.codex/*`, `.agents/*`, and `opencode.json` add `opencode-mirror` and `codex-mirror`.
- `src/E128.Analyzers/*` adds `severity-reason`, `severity-reason-test`, `analyzer-release`, `rule-count`, `analyzer-metadata-test`, and `release-metadata`.
- `.editorconfig` and `.globalconfig` add `severity-reason` and `severity-reason-test`.
- `src/E128.Analyzers.CodeFixers/*` and `tests/E128.Analyzers.Tests/*` add `fixer-decline`, `fixer-strict`, `fixer-await`, and `fixer-await-test`.
- `scripts/internal/fixer-*` adds the four fixer gates, so an allowlist edit alone runs its ratchet.
- `.claude/hooks/*` and `.codex/hooks/*` also add `shell`.
- `tests/*`, a project file, a targets file, a solution file, or `global.json` adds `build-release`.

The ship keeps the push path short. The deep checks run in `scripts/check.sh` and `--all` only: `ci-category`, `ratchet-gates-test`, `roslyn-band`, `tool-self-tests`, `lode`, `frontmatter`, `suppression`, `suppression-test`, and `clone-scan`. Run `scripts/check.sh --all` before a large audit or gate change.

A path under `src/`, `tests/`, or a project, props, targets, solution, `global.json`, or `nuget.config` file adds `build` and `test`. A docs or script change compiles no C# code, so it runs neither. An empty change set runs the floor plus `build` and `test`, because nothing else proves the tree compiles.

The ship and a bare check run the test gate with `scripts/test.sh`. Only `--all` runs `scripts/coverage.sh`, and CI owns the coverage floor.

`scripts/check.sh` writes the change-set hash, the code hash, and the gates that passed to `.claude/tmp/check-pass` after a green run. A later run on the same tree reuses the stamp in under a second, so a check during development is not repeated by the ship. `--no-reuse` forces a full run on request. A stamp from `--all` satisfies a later ship, because it holds the coverage run. A ship stamp never satisfies `--all`.

`lib.sh` computes the change-set hash with `change_set_hash`. The function builds a tree from a temporary index, so the hash does not depend on the staging state. `code_change_set_hash` builds the same tree with `lode/` and `plans/` held at the base, and it keeps `lode/decisions/` because the architecture tests read it. A Lode edit or a timestamp bump therefore changes only the change-set hash. The next run reuses `format`, `build`, `build-release`, `dogfood`, and `test`, and reruns every other gate. Ceiling: a deleted Lode file that a `docs/` link names keeps the code hash. CI runs the link test on every push.

The check runs `build` first. A failed build stops the run, because a compile error makes later results noise. A failed gate prints the last 30 lines of its output, so the cause shows without a second run. `--json` adds a `seconds` object per gate and a `ratchets` array. The text summary prints each ratchet trend, as [Allowlist Ratchets](#allowlist-ratchets) describes.

A commit made outside the ship must run `scripts/check.sh --ship` first. [Commit Guard](#commit-guard) lists what `commit.sh` verifies.

## Allowlist Ratchets

Three allowlists freeze existing debt: `fixer-strict-warnings-allowlist.txt`, `fixer-decline-allowlist.txt`, and `non-ci-test-allowlist.txt` under `scripts/internal/`. `allowlist_ratchet` in `lib.sh` compares each entry count with the merge base. The count can fall. A rise fails the gate unless the merge base already holds a `# ratchet-approved: COUNT REASON` line. That count must cover the new total. A marker added in the proposed change approves nothing, so the change cannot approve its own growth. The marker lands in the base branch before the growth.

- `fixer-strict-warnings.sh` selects every test file that calls `CodeFixTestRunner.RunAsync` or `RunKeepDiagnosticAsync`, whatever its name.
- `ci-category-guard.sh` fails on a non-CI `Category` trait that the allowlist does not name, so a retag out of CI needs approval. With `--trx DIR`, it fails when an assembly ran fewer CI tests than its floor in `ci-test-floor.txt`. A lower floor than the base needs the same approval marker. `--write-floor` raises the floors from a run.

The ship set leaves out `runtime-matrix`, `lint-yaml`, `hook-test`, `permission-parity`, `harness-parity`, `coverage-fixtures`, `package-tests`, `dogfood`, and the fixture suites `verify-and-ship-test`, `analyzer-release-check-test`, `tdd-track-test`, and `gate-plan-test`. CI runs each of them on every push to main. `scripts/check.sh --all` still runs the full superset for a manual preflight.

## Version Inference

`scripts/internal/version-bump.sh` picks the bump level from the commit subjects that exist before the squash, the release-note rows, and the changed files since the merge base. The ship script passes the final message with `--message`. The bump script treats it as one more commit, so a `feat:` or breaking marker in the final message raises the bump level. Use `--no-version-bump` to skip the bump. Pass `--base REF` after a merge, where the merge base with main is HEAD itself. The CI gate names the exact command in its failure message.

The CI job installs the SDK from `global.json` before the version gate. The gate runs the semver tool with `dotnet run`, so a runner image with an older SDK patch fails the tool. The gate then reports the tool error, not a bad version. A patch bump of the SDK pin can break this gate on the next push.

The ship script bumps `E128.Analyzers` only. The bump script computes the target from the version on the merge base, so a repeat run gives the same version. The ship script runs the bump only when `gate-plan.sh` reports `version_bump=true`, which needs a changed file under `src/E128.Analyzers/`. A change to the analyzer README alone skips the bump, and the bump script updates the README install version in the same change. Package metadata counts as a source change.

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

`scripts/verify-and-ship-test.sh` runs the script in temporary git repositories under `.claude/tmp/`. Each repository has a local bare remote. Fake `format`, `check`, `rule-count`, `version-bump`, `gate-plan`, `fix-replay`, `perf-gate`, and `precommit` scripts log each call. The fake check writes a real stamp. The real `lib.sh`, `stage.sh`, `commit.sh`, and `failure-classes.txt` run unchanged. Three cases swap in the real `precommit.sh` and copy `integrity-guard.sh` beside it. One of them stages an analyzer source change without a bump and expects the release gate to block it. Four cases swap in the real `version-bump.sh` to check that the final message sets the bump level. The fake gate plan reports `version_bump=true` unless a case sets `VAS_NO_BUMP=1`.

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
- `--checked` on an unchecked tree is blocked. A stamp that skipped a required gate, or that covers unstaged content, is blocked. `--skip-tests` waives only the build and test gates.
- A fix commit without a known `Failure-Class` trailer is blocked.
- A rule-count drift beyond the version stops the ship and restores the snapshot. A version drift of another width ships.
- The `--replay` option runs the fix replay after the check, and a failing replay stops the ship.
- The real `check.sh` runs over logging stubs. An unchanged tree reuses every gate. A Lode edit reuses the build and the tests. A decision record edit reruns the build. A failed build stops the run, and a failed gate prints its detail.
- The real precommit scan blocks an email address or a home path that sits in an earlier unpushed commit. The test builds each value at run time, so the test file holds neither.
- The real precommit scan blocks a staged analyzer source change with no version bump, and passes the same staged change with a bump.
- A failing snapshot regeneration stops the run before any history change.
- A rejected push keeps the commit and prints the original `HEAD` with the restore command.
- One squashed commit over an existing upstream, with the old pushed tip kept as the parent and the scan seeing every unpushed file.
- One squashed commit on a first push.
- The gate order: format, bump, rule-count, check, replay with `--replay`, perf-gate with `--perf`, precommit. The check runs after the bump and keeps the format step.
- The `--perf` option runs the performance gate before staging, and a failing gate stops the ship.
- The `--no-version-bump` option, and the automatic skip when the change set holds no analyzer source.
- The `--json` option.
- The `--skip-tests` option drops the build and test gate and keeps the document gates.
