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

`scripts/verify-and-ship.sh` runs the pipeline: format, bump, check, stage,
squash, scan, commit, push. This skill keeps the judgment steps.

**1. Context.** Run `git fetch origin --quiet`, `scripts/status.sh --classify --json`,
and `scripts/branch.sh --json`. A `behind` above zero means `origin/main` moved
after the branch was cut: report it and stop. Never rebase or force-push.

**2. Chores.** Run only what the change set needs.

- Rules changed: `scripts/internal/analyzer-release-check.sh --json`. Fix a
  `missing`, `duplicates`, or `orphans` row.
- README drift: `scripts/readme-table-diff.sh --analyzer --json`.
- Analyzer source changed: `scripts/internal/version-bump.sh E128.Analyzers`,
  then `scripts/internal/analyzer-promote.sh --json`. The bump is idempotent.
- Analyzer source or `scripts/` changed: the `readme-auditor` agent.
- Agent definition changed: `scripts/internal/opencode-agents.sh sync`.

**3. Message.** Read `scripts/diff.sh --staged --json`, then write one
conventional summary. Cap the subject at 72 characters. No email address. Never
name Claude Code or Anthropic.

**4. Ship.** Run `scripts/verify-and-ship.sh --message "<subject and body>"`.
Every invocation runs the full local check, including non-C# changes and the
CI script gates; never pass `--skip-tests` on your own judgment. A failure stops
the run. Report its output. Never retry a step by hand.

**5. Pull request.** Run `gh pr create --title "<subject>" --body "<body>"` when
the branch is not `main` and no pull request exists. Omit a section that does
not apply: Executive Summary, Code Changes, Tests and Tooling, Review Guide,
Rollback, Links. Name what did not run. No email address. No footer.

**Dry run.** Run `scripts/format.sh --check`, `scripts/check.sh --all`,
`scripts/internal/analyzer-release-check.sh --json`,
`scripts/readme-table-diff.sh --analyzer --json`, and
`scripts/internal/opencode-agents.sh check`. Report each result and stop.

**Rules.** Ship every pending change in one commit. `/yeet` authorizes one push
and one pull request. A PII, build, or test failure halts the run. Re-read each
`.cs` file after the format step before you edit it again.
