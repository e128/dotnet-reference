---
name: yeet
description: >
  Ship it, formats, builds, tests, commits, and pushes.
  Accepts --skip-tests flag to skip build+test when caller already verified them.
  Triggers on: ship it, yeet, push it, commit and push, deploy this, we're done,
  verify and ship, ship this branch.
  For preflight, preflight check, quality check, pre-commit check, or ready to commit,
  run with --dry-run: the quality gate only, no commit or push.
argument-hint: "[--skip-tests] [--dry-run]"
---

# Yeet Skill

Ship it. Quality gate + commit + push in one autonomous pass.

## Modes

| Invocation           | Behavior                                        |
| -------------------- | ----------------------------------------------- |
| `/yeet`              | Full: PII + format + build+test + commit + push |
| `/yeet --skip-tests` | Fast path: PII + format only. Skips build+test  |
| `/yeet --dry-run`    | Quality gate only: no commit or push            |

## Steps

### 0. Gather context (parallel batch)

Run all in a single parallel message:

```
A) scripts/status.sh --json               (working-tree status)
B) scripts/status.sh --classify --json    (classification + cs_changed + analyzers_or_scripts_changed)
C) git fetch origin --quiet               (refresh origin refs)
```

Then, after C finishes, run:

```
D) scripts/branch.sh --json               (branch info, ahead/unpushed counts)
```

D reads the refs that C just refreshed, so C must complete first.

**Read directly from `status.sh --classify --json` (B):** it emits
`{classification, cs_changed, analyzers_or_scripts_changed}`: no manual derivation.
- `classification` is one of `clean` / `docs-only` / `code` / `mixed`
- `analyzers_or_scripts_changed` is already computed (any changed path under `src/*Analyzers*/` or `scripts/`)

**Then:**
- If `cs_changed == 0` AND `--skip-tests` not explicit → auto-enable `--skip-tests`, log: "No .cs files changed, skipping build+test". Build+test covers .NET only, so any change set with zero `.cs` files (docs, config, scripts, lode) cannot change its outcome. Classification alone is not the trigger: a `mixed` set with no `.cs` files still skips.
- Cache: `cs_changed`, `analyzers_or_scripts_changed` (from B), `ahead`, `unpushed`, `upstream` (from D, `scripts/branch.sh`), `has_changes` (from A: `staged + unstaged + untracked > 0`)

**`unpushed` (from D) is not optional to check.** A branch can have a clean working tree and still carry local commits the remote has never seen (no upstream configured, or commits made after the last push). `unpushed > 0` always means step 2's push (and PR creation) must run, even when there is nothing new to commit.

**Staleness guard (from D).** A branch cut from a stale local `main` produces a
pull request that conflicts on every file both sides touched. Read `behind`
from the D output (`scripts/branch.sh --json`).

A `behind` above zero means `origin/main` moved on after this branch was cut.
Report the count and the branches that landed. Stop and ask before you ship.
Do not rebase or force-push on your own initiative: both rewrite published
history.

### 1. Format + build + test

**A) Format (conditional):**
Only if `cs_changed > 0`:
```bash
scripts/format.sh --changed
```
Skip with "Format skipped: no .cs files changed" if zero. Scoped to changed files only, a full-solution format pass (unscoped `scripts/format.sh`) picks up jb-cleanup findings in unrelated files never touched by this change and turns an unrelated pre-existing warning into a blocked ship. Full-solution format is a deliberate, separate action, not part of every yeet.

If format produces changes and the working tree was previously clean, those changes become the commit.

After format, re-check working tree state. If still no changes (format found nothing, and `has_changes` was false):
- If `unpushed == 0` → "Nothing to yeet: working tree is clean, nothing unpushed." **Stop.**
- If `unpushed > 0` → there is nothing new to stage, but the unpushed commits themselves can contain `.cs`/analyzer/script changes the remote has never been checked against, a clean working tree does NOT mean "nothing to verify." Re-derive `cs_changed`/`analyzers_or_scripts_changed` from `scripts/branch.sh --files` (diff against `main`, not the working tree) and run step B below against that file list before continuing to step 2's **push-only path**. Do not run steps C, D, or E here: they edit files, and a clean tree has no commit to hold those edits. Run C.1 and C.2 read-only. If either reports an issue, stop and tell the user.

**B) Build + test (conditional):**
Skip if `--skip-tests` (explicit, or auto-enabled because `cs_changed == 0`).
```bash
scripts/check.sh --all
```
Step A already formatted the changed files, so the format check inside `check.sh` passes. Never pass `--no-format` (`.claude/rules/quality-gates.md`).
If exit code is non-zero → **stop and report failures.**

**C) Analyzer release files and README (every run, when an analyzer project exists):**
Run this step when the repo has a Roslyn analyzer project (a `src/*Analyzers*/` project). Resolve the project name with `scripts/solution-inventory.sh --json`. Call it `<AnalyzerProject>` below. Skip the whole step only when no analyzer project exists. Both checks are read-only and cheap, so they run on every yeet, including a docs-only change set.

**C.1) Release file validation:**

```bash
scripts/internal/analyzer-release-check.sh --json
```

Parse the JSON output. If `status` is `"issues"`:
- **`missing`** array → add each ID to Unshipped.md with the correct Rule ID, Category, Severity, and Notes from the analyzer source
- **`duplicates`** array → remove each from Unshipped (Shipped wins)
- **`orphans`** array → remove each orphaned entry from Unshipped.md
- Verify table format consistency: aligned-column markdown, column order `Rule ID | Category | Severity | Notes`

**C.2) README rule table:**

```bash
scripts/readme-table-diff.sh --analyzer --json
```

If `drift` is true:
- **`missing_from_readme`** → add a row for each rule ID, with the title, the description, and the code-fix column from the analyzer source
- **`extra_in_readme`** → remove the stale row
- **`code_fix_mismatches`** → correct the code-fix column
- Repad the table so every column shares one width (`.claude/rules/common-gotchas.md`)

**C.3) Version bump:**
Run this when any file changed under the analyzer source scope: `<AnalyzerProject>`, `E128.Analyzers.Union`, or `E128.Analyzers.CodeFixers`. Package metadata counts, so a `.csproj` change alone needs the bump.
```bash
scripts/internal/version-bump.sh <AnalyzerProject>
```
The script picks the level (major, minor, or patch) from commit subjects and from rules added to `AnalyzerReleases.Unshipped.md`. It computes the target from the merge base with `main`, so a second run changes nothing. Pass `major`, `minor`, or `patch` to override. Skip with "Analyzer version bump skipped, no analyzer source changes" only when the scope has no changed file. The CI gate `scripts/internal/analyzer-release-check.sh` fails the push for an in-scope change with a version equal to the base.

If the version was bumped, re-read the csproj before any subsequent edits.

**C.4) Release promotion (every run that promotes rules):**

```bash
scripts/internal/analyzer-promote.sh --json
```

This step runs after C.3 and before the squash commit. It moves every `### New Rules` row and every `### Changed Rules` row from `AnalyzerReleases.Unshipped.md` into a `## Release <version>` section at the top of `AnalyzerReleases.Shipped.md`, then leaves Unshipped with its table headers and no rows.

- Parse `status`. `promoted` and `empty` both pass.
- A non-zero exit with "already has a release section" means C.3 did not bump. Bump first, then run this step again.
- A `Removed Rules` row stays in Unshipped. Add the release note by hand.
- Verify with `scripts/internal/analyzer-release-check.sh --json` and expect `"status":"clean"`.

If any fixes are needed, apply them silently (auto-approval per project rules). Log what was fixed.

**D) README freshness (conditional):**
Only if any staged or unstaged changes touch analyzer source (`src/*Analyzers*/`) OR `scripts/`:

Spawn the `readme-auditor` agent:
```
Agent(subagent_type="readme-auditor",
      prompt="Audit all README.md files for staleness and auto-fix drift.")
```

The analyzer README rule table is already checked in C.2. This step covers every other README claim.

If the agent produces edits, they become part of this commit. No separate commit.

Skip with "README check skipped: no analyzer or script changes" if neither path is touched.

**E) opencode agent mirror (conditional):**
Only if any staged or unstaged changes touch `.claude/agents/` or the generated
`.opencode/agents/` and `.opencode/agent-assets/` trees:

```bash
scripts/internal/opencode-agents.sh sync --json
```

This regenerates the `.opencode/agents/` mirror from the source definitions in
`.claude/agents/` so both harnesses run the same agents. Report the generated count.
The regenerated files become part of this commit. Never hand-edit files under
`.opencode/agents/` or `.opencode/agent-assets/`. Edit `.claude/agents/` and let
the script regenerate.

Skip with "Agent mirror skipped: no agent definition changes" when neither path is touched.

**If `--dry-run`**: nothing may write a file. Use `scripts/format.sh --check` in step A. Skip C.3 (version bump), D (README edits), and E (mirror sync). Run C.1 and C.2 read-only and report each issue as "would fix". Run C.4 as `scripts/internal/analyzer-promote.sh --dry-run --json` and report the rows it would promote. Run `scripts/internal/opencode-agents.sh check` for E. Report the gate results and **stop here.** Do not continue to step 2.

### 2. Stage + commit + push

**Push-only path**: no working-tree changes (`has_changes` false and format made none) but `unpushed > 0`:
- `unpushed == 1`: nothing to stage or squash, the single existing commit is already push-ready. Skip straight to **Push** and **Create PR** below.
- `unpushed > 1`: always squash the unpushed commits into one before pushing, even with no new changes. Run `git reset --soft HEAD~<unpushed>`, which leaves commits the remote already has untouched. Then re-stage everything (`scripts/internal/stage.sh --include-new`), run the PII scan, craft a commit message from the full squashed diff, and commit, same as the squash sub-step in the normal path below, then continue to **Push** and **Create PR**.

**Normal path**: there are new working-tree changes to commit:
- **Stage**: `scripts/internal/stage.sh --include-new` (stages all modified tracked + new untracked, excluding secrets)
- **PII scan**: `scripts/internal/precommit.sh` (checks staged diff for home paths, email addresses, and secrets via gitleaks, stop if fail)
- If lode files staged, show brief summary table (path + one-line change description)
- **Squash (always)**: fold every unpushed local commit and the new changes into one commit. Use `unpushed` from cached step 0:
    - `unpushed >= 1`: `git reset --soft HEAD~<unpushed>`, re-stage with `scripts/internal/stage.sh --include-new`, then commit as one. A new commit on top of an unpushed commit never ships as a second commit.
    - `unpushed == 0`: commit normally. The new commit is the only one.
    - Squash only commits the remote has never seen. Never squash a pushed commit, because that needs a force push.
- **Craft commit message**: always generate a fresh message from the actual diff, never reuse a prior commit message:
    - Run `scripts/diff.sh --staged --json` to inspect staged stats
    - Synthesize a **conventional commit** summary: `type(scope): imperative summary` covering the full changeset
    - If the branch had multiple distinct concerns, name both in the subject or use a multi-line body
    - Subject line must be <=72 chars. Use a body for detail when > 1 major concern
    - Never truncate the subject: if the auto-generated one ends in `...`, it is wrong
    - **No email addresses**: never put an email in the message or any trailer, `commit.sh` rejects it
    - **Never name Claude Code or Anthropic**: no attribution trailer, no footer. `commit.sh` rejects the phrase
- **Commit**: `scripts/internal/commit.sh --skip-precommit "message"` (precommit already ran above)

**Both paths converge here:**
- **Push**: `git push` (with `-u origin <branch>` if no upstream set). This step is mandatory whenever `unpushed > 0`, whether or not a new commit was just made.
- **Create PR**: if the current branch is not `main`, create a pull request:
  ```bash
  gh pr create --title "<commit subject line>" --body "<body>"
  ```
    - Title: reuse the commit subject line (the `type(scope): summary` part)
    - Body: use these sections, and omit one that does not apply: `## Executive Summary` (problem, cause, fix, and measured results with test conditions), `## Code Changes`, `## Tests and Tooling` (name what did not run), `## Review Guide`, `## Rollback`, and `## Links` for work items. Do not invent causes, measurements, or test results. Never name Claude Code or Anthropic. End with no footer. Never include an email address anywhere in the body
    - Before `gh pr create`, scan the title and body for `Claude Code` and `Anthropic`. Remove every hit
    - If a PR already exists for this branch, skip PR creation silently
    - Report the PR URL at the end

## Rules

- **All pending changes ship together**: never unstage, cherry-pick, or exclude files from the commit. Everything in the working tree goes into one commit. Do not ask whether to include specific files.
- **Fully autonomous**: no user prompts during execution, except the staleness guard in step 0 (`behind` above zero). Invoking `/yeet` is the user's approval for the push and the PR (`.claude/rules/auto-approvals.md`).
- **Stop on failure**: PII fail, build fail, or test fail halts the pipeline
- **No email addresses**: never in a commit message, trailer, or PR body. The PII scan blocks real emails in the staged diff and `commit.sh` rejects an email in the message, `user@example.com` placeholders are allowed
- **No Claude Code attribution**: never name Claude Code or Anthropic in a commit message, trailer, or PR body. `commit.sh` rejects the phrase and the PR step scans the body
- **Single commit per push, always**: squash every unpushed local commit, with any new changes, into one commit before `git push`. Count with `unpushed`, never `ahead`. Skip the squash only when `unpushed == 1` and there are no new changes.
- **Unpushed local commits always ship**: a clean working tree is not a reason to stop if `unpushed > 0`. Check `scripts/branch.sh --json` unconditionally. Never rely on working-tree state alone to decide whether a push is needed.
- **Do NOT auto-commit or push again** after completing these steps, one-time action
- **`--dry-run` stops after step 1**: quality check only, no file writes
- **Format is scoped to changed files**: `scripts/format.sh --changed` runs only when `.cs` files changed. Skipped on docs-only/config-only changes.
- **Re-read gate**: if format ran (step 1A), all `.cs` file contents are stale. Do NOT Edit any `.cs` file after step 1 without re-reading first.
- **Analyzer release files and README ship accurate on every run**: `AnalyzerReleases.Shipped.md`, `AnalyzerReleases.Unshipped.md`, and `src/E128.Analyzers/README.md` are checked on every yeet, even a docs-only change set. A new rule that is missing from either file blocks the ship. The squash commit carries no rule row in Unshipped: step C.4 moves every row to Shipped under the bumped version first.

## Troubleshooting

- **PII scan finds home directory paths**: replace with relative paths or env-var substitution
- **Format changes files unexpectedly**: expected after editorconfig updates. Review diff, re-run build
- **Build passes but tests fail**: do not commit. Fix tests first
- **Full-solution format/jb-cleanup needed**: run `scripts/format.sh` (unscoped) manually as a separate action. Not part of yeet
