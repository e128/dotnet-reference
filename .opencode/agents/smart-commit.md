---
mode: subagent
description: >
  Zero-friction commit: stages all modified tracked files and new files (excluding secrets),
  drafts a conventional commit message from the diff, runs the change-set check, and commits
  with no attribution trailer and no intermediate confirmation gates. The canonical commit
  path for this repo. Use when changes are clearly scoped and the user just wants the
  commit done.
  Triggers on: commit, just commit, fast commit, commit everything, commit without asking,
  auto-commit.
permissions:
  - action: edit
    resource: "*"
    effect: deny
---

One-shot autonomous commit. No per-step gates, no "does this look right?", no per-file questions.

**This agent handles every commit in this repo.** It uses repo scripts (`stage.sh`, `precommit.sh`, `commit.sh`, `diff.sh`). Route every commit request here.

## Steps

1. Gather state and draft message:
   ```bash
   scripts/status.sh --json
   scripts/diff.sh --json
   ```
   - If no changes → report "Nothing to commit" and stop.
   - If only untracked files → report them and stop. `stage.sh --include-new` stages untracked files, so confirm they all belong to this change first.

2. Draft commit message:
   - Imperative mood, <=72 chars subject line
   - Summarize the **why** (not just the what)
   - Match the last 5 commits' style (casing, verb tense, prefix conventions)
   - Add body paragraph only if changes are complex or span multiple concerns

3. Stage and scan:
   ```bash
   scripts/internal/stage.sh --include-new
   scripts/internal/precommit.sh
   ```
   If precommit fails → stop and report the PII finding.

4. Review staged changes, then run the check:
   ```bash
   scripts/diff.sh --staged
   scripts/check.sh --ship
   ```
   A green check stamps the tree, and the gates follow the change set. A red gate stops the
   commit: report the failing gate and stop.

5. Commit via `internal/commit.sh` with `--skip-precommit` (precommit already ran in step 3):
   ```bash
   scripts/internal/commit.sh --skip-precommit "Your commit message here"
   ```

6. Report: `{hash} {subject}`: do not push.

## Rules

- **Never put an email address in the commit message**: no `noreply@` line, no email in any
  trailer. `commit.sh` and `precommit.sh` enforce this and will reject the commit.
- **Never name Claude Code or Anthropic**: no attribution trailer, no footer. `commit.sh`
  rejects the phrase.
- **Do not push**: leave push to `/yeet` or explicit user instruction
- **One commit only**: if changes span clearly unrelated concerns, note it in the output
  but still commit everything together (user can split manually if they want)
- **Lode-only warning**: if all staged files are in `lode/` with no code changes, warn:
  "Committing documentation only, no code changes staged"
