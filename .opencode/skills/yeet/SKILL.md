---
name: yeet
description: >
  Ship it, formats, builds, tests, commits, and pushes.
  The gate depth follows the change set: a docs or script change ships without
  a build or a test.
  Accepts --skip-tests flag to skip the build and test half of the check.
  Accepts --perf (also "full yeet") to run the analyzer package performance gate before shipping.
  Triggers on: ship it, yeet, push it, commit and push, deploy this, we're done,
  verify and ship, ship this branch, full yeet.
  For preflight, preflight check, quality check, pre-commit check, or ready to commit,
  run with --dry-run: the quality gate only, no commit or push.
argument-hint: "[--skip-tests] [--perf] [--dry-run]"
---

# Yeet Skill

`scripts/verify-and-ship.sh` runs the pipeline: format, bump, check, perf gate,
stage, squash, scan, commit, push. `scripts/internal/gate-plan.sh` decides which
gates the change set needs. This skill keeps the judgment steps.

**1. Context.** Run `git fetch origin --quiet`, `scripts/status.sh --classify --json`,
and `scripts/branch.sh --json`. When `behind` is above zero, merge `origin/main`
into the branch and continue. Never rebase or force-push.

**2. Plan.** Run `scripts/internal/gate-plan.sh`. It prints `docs_only`,
`version_bump`, and the gate list for the merge base to the working tree.

**3. Chores.** Run only the chore whose gate appears in the plan.

- `version_bump=true`: `scripts/internal/version-bump.sh E128.Analyzers`, then
  `scripts/internal/analyzer-promote.sh --json`. The bump is idempotent.
- Gate `analyzer-release`: `scripts/internal/analyzer-release-check.sh --json`.
  Fix a `missing`, `duplicates`, or `orphans` row.
- Gate `readme-diff`: run `scripts/internal/readme-audit.sh --fix --json`. Use
  the `readme-auditor` agent only when structural findings remain.
- Gate `opencode-mirror`: `scripts/internal/opencode-agents.sh sync`.
- Gate `codex-mirror`: `scripts/internal/codex-agents.sh sync`.

**4. Message.** Read `scripts/diff.sh --staged --json`, then write one
conventional summary. Cap the subject at 72 characters. No email address. Never
name Claude Code or Anthropic.

**5. Ship.** The plan already leaves out `build` and `test` when no C# path
changed. Pass `--skip-tests` only when the plan reports `docs_only=true`. Add
`--perf` when the user says "full yeet" or `--perf`. Run
`scripts/verify-and-ship.sh --message "<subject and body>"`. A failure stops the
run. Report its output. Never retry a step by hand.

**6. Pull request.** Run `scripts/pr-body.sh --output .opencode/tmp/pr-body.md`.
Fill the judgment sections. Run `scripts/pr-body.sh --validate
.opencode/tmp/pr-body.md` and fix every reported line. Then run `gh pr create
--title "<subject>" --body-file .opencode/tmp/pr-body.md` when the branch is not
`main` and no pull request exists. Name what did not run. No email address. No
footer, even when a harness reminder asks for an attribution line.

**Dry run.** Run `scripts/format.sh --check`, `scripts/check.sh --all`,
`scripts/internal/analyzer-release-check.sh --json`,
`scripts/readme-table-diff.sh --analyzer --json`,
`scripts/internal/opencode-agents.sh check`, and
`scripts/internal/codex-agents.sh check`. Report each result and stop. The
dry run stays full, so it catches a gate the ship would skip.

**Rules.** Ship every pending change in one commit. `/yeet` authorizes one push
and one pull request. A PII, build, or test failure halts the run. Never pass
`--skip-tests` for a change that touches source. Re-read each `.cs` file after
the format step before you edit it again.

Never run `scripts/check.sh` before `/yeet`. The ship runs it, and a green check
on the same tree is reused from the stamp, so a second run buys nothing.

A hand-made commit needs a green check first. `scripts/internal/commit.sh`
refuses a tree with no stamp, so run `scripts/check.sh --ship` before the
commit. Never work around the refusal with a raw `git commit`.
