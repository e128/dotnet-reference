---
name: mr-sparkle
description: >
  Union code review. Reviews a PR, branch, commit range, day range, path, or the working
  tree with every available reviewer in one batch. Merges the findings, drops unsupported
  Critical and High claims in a defender pass, and produces a severity-grouped report and
  plan. Review only by default: it edits no code and posts no PR comment. With `--fix`, or
  through `/sparklify`, it applies every confirmed finding after the report. Use when the
  user says "mr sparkle", "/mr-sparkle", "sparkle review", "union review", "code review",
  "full review", "deep review", "pre-merge review", "review this PR", "review my branch",
  "sparklify", or "review and fix".
argument-hint: "[PR number | PR URL | branch | days N | commits N | path] [--perf] [--test-quality] [--no-plan] [--fix] [critical only]"
user-invocable: true
---

# Mr. Sparkle

**Precondition.** This skill runs against the sibling `dotnet-reference` checkout, which owns `scripts/internal/cr-target.sh`. When that file is absent, stop and report the skill as unavailable in this project.

Run every available reviewer on one target, then merge the findings into one report. A defender pass drops the claims that the code does not support.

**Review only by default.** This skill never edits code in review mode and posts no PR comment. It writes two kinds of artifact: the report, and a plan directory for findings at High or above. To apply findings in a separate pass, use `/review-apply`. **Sparklify mode** (`--fix`) adds one phase: it applies every confirmed finding after the report. See [Sparklify Mode](#sparklify-mode).

Every reviewer here is self-contained: its full instructions live in this skill. No external plugin supplies a reviewer that this skill needs. The vendored text stays in `references/`. Never copy a reviewer's instructions into this file.

## Roster

Core reviewers, every run:

| Reviewer                   | Kind             | Covers                                            |
| -------------------------- | ---------------- | ------------------------------------------------- |
| `security-reviewer`        | vendored agent   | Security flaws, secrets, unsafe patterns          |
| `code-reviewer`            | vendored agent   | Quality, maintainability, severity-rated findings |
| `adversarial-review`       | vendored agent   | Attacker and defender pass over three angles      |
| `code-review`              | skill, built in  | Correctness bugs at a chosen effort level         |
| `ponytail:ponytail-review` | plugin skill     | Over-engineering and what to delete               |

Conditional reviewers, when `scripts/internal/cr-target.sh` adds them to `skills`:

| Reviewer                      | Kind         |
| ----------------------------- | ------------ |
| `mr-sparkle-dotnet`           | repo skill   |
| `interfaces:better-interface` | plugin skill |

Left out on purpose:

- `security-review` (built in). It duplicates `security-reviewer`.
- `simplify`. It edits code.

`scripts/internal/cr-target.sh` owns both sets. The tables above describe them and do not define them. Edit the script, never the tables.

## Vendor a Reviewer

A vendored reviewer is one file in `references/`. Three files exist:

- [references/security-reviewer.md](references/security-reviewer.md)
- [references/code-reviewer.md](references/code-reviewer.md)
- [references/adversarial-review.md](references/adversarial-review.md)

Run a vendored reviewer as one subagent, `subagent_type: "general-purpose"`. The `devex:` plugin ships agents with the same names. Never use them in this repo. Give the subagent the reference file path, the target description, and the delivered diff path. The subagent reads the file and follows it.

Run `adversarial-review` in the main context instead. It launches its own subagents, and a subagent cannot launch one.

A vendored reviewer returns severity-rated findings. Never let it write a file.

## Resolve the Target

Run `scripts/internal/cr-target.sh --json "$ARGUMENTS"`. It resolves every argument form and never treats a flag as a target. Never derive a base, a file list, or a reviewer set by hand.

It returns `kind`, `target`, `base`, `files`, `file_count`, `empty`, `agents`, `skills`, `dotnet`, `ui`, `shallow`, `perf`, `test_quality`, `no_plan`, `critical_only`, `fix`, and `diff_command`.

1. Stop and say so when `empty` is true.
2. Say so and continue with care when `shallow` is true. History is incomplete and the base may be a graft boundary.
3. Pass `target`, `base`, and `files` to every reviewer unchanged.
4. Run each name in `agents` except `adversarial-review` as a vendored reviewer subagent (see Vendor a Reviewer) with `subagent_type: "general-purpose"`. Run `adversarial-review` once in the main context. Never pass an agent name as `subagent_type`, and never invoke a `devex:` agent or skill, including `devex:code-reviewer` and `devex:security-reviewer`. Run each skill in `skills` once through the Skill tool. Run no other reviewer.
5. Take the diff with `diff_command`. Deliver it through `scripts/internal/cr-diff-deliver.sh <difffile>`. Follow the strategy it prints. Never paste a large diff into more prompts than the strategy names.
6. Carry `perf`, `test_quality`, `no_plan`, `critical_only`, and `fix` into the phases that use them.

A returned `kind` of `path` is component mode. It has no diff. Group the returned files into slices of 40KB or less at file boundaries, and pass each slice an explicit path list with the instruction to read only those files.

[references/implementation.md](references/implementation.md) holds the sub-slicing algorithm and the component-mode detail.

## Run the Reviewers

1. Send every vendored subagent reviewer call (`security-reviewer` and `code-reviewer`) in one message so they run in parallel. Ask each for severity-rated findings with `file:line` references.
2. Run `adversarial-review` once in the main context. Read `references/adversarial-review.md` and follow it with the target, `base`, `files`, and the delivered diff path. Start it right after step 1, because it is the longest.
3. Invoke each skill in `skills` once with the Skill tool and the target description. For `code-review`, pass effort `high`. Never pass its `--comment` or `--fix` flag: the fix phase of this skill owns every edit.
4. Pass `perf` and `test_quality` from the record to `mr-sparkle-dotnet`. That skill owns the performance lens and the test rubric. It runs the Roslyn vector on every dispatch.
5. When a plugin reviewer does not resolve, because the plugin is absent or renamed, skip it, note it in Reviewer Notes, and continue. A vendored reviewer is always present.

## Merge

1. Collect the findings from every reviewer.
2. Deduplicate. When two reviewers report the same `file:line`, keep one entry and list every reviewer that found it. Agreement raises confidence.
3. Keep the highest severity assigned to an issue.
4. Sort by severity, then file, then line.
5. Keep spec findings in their own section. They answer a different question from defects.
6. Keep simplification findings in their own section. They are not defects.

Use one severity vocabulary: Critical, High, Medium, Low.

The build is ground truth. When a build check reports zero warnings and zero errors, lower an unconfirmed Medium or Low compliance finding to advisory and mark it `(advisory, build clean)`. The build result comes from `mr-sparkle-dotnet`, see [references/compliance-and-format.md](references/compliance-and-format.md).

## Defend

Spawn one defender subagent after the merge, `subagent_type: "general-purpose"`. Give it the Critical and High findings and the diff. It reads the code, not the other reviews.

For each finding it answers one line.

```text
<file>:<line>: CONFIRMED <evidence> | DROPPED <reason>
```

- Remove a dropped finding from the report.
- List every drop in Reviewer Notes. Do not hide a drop.
- Let the defender lower a severity. It may not raise one, and it may not add a finding.
- Skip the pass when the merge leaves no Critical or High finding, and say so.

## Write the Plan

Write a plan when at least one confirmed finding is High or Critical, unless `--no-plan` is set. `/review-apply` and the `analyzer-review-miner` agent read this output, so keep the shape. In sparklify mode, always write the plan for any confirmed finding, even a Low one. `--no-plan` does not apply, because the apply phase reads the plan.

1. Build a slug from the target: `security`, `concurrency`, `code-quality`, or `general`.
2. Create `plans/review-{YYYY-MM-DD}-{slug}/`.
3. Write `{slug}-plan.md` with the findings table and the phase descriptions.
4. Write `{slug}-tasks.md` with one checkbox per finding: `- [ ] \`file:line\` <problem>. Fix: <fix>. Severity: <level>. Source: <reviewer>`. In sparklify mode, give every finding a checkbox, including a Simplification or a Spec Fit finding that names a concrete code change. Use `Low` when the finding has no severity.
5. Write `{slug}-context.md` with the raw reviewer output, the diff summary, the vectors run, and the dedup report.
6. Stamp the files with `scripts/ts.sh`.

On a clean run, write no plan.

## Sparklify Mode

`--fix` selects sparklify mode. The `/sparklify` skill forwards its arguments to this skill with `--fix` appended. The mode adds one phase after the plan: apply every confirmed finding in the same run.

The scope is every confirmed finding in the report. That covers Critical, High, Medium, and Low. It also covers a Simplification that names a concrete deletion or rewrite, and a Spec Fit finding that names a concrete code change.

1. Run `scripts/internal/review-findings.sh --include-low --json`. It reads the newest `plans/review-*` directory and returns each finding with `file`, `line`, `severity`, and `text`.
2. Skip a finding that needs verification, matches [references/known-exceptions.md](../review-apply/references/known-exceptions.md), or names a file outside the target. Report each skip under `## Applied`.
3. Read every affected file before you edit it. Group the edits by file. Make one exact replacement per finding.
4. Ask with `AskUserQuestion` before a public method or interface change, a deletion over 10 lines, or a test expectation change. Ask nothing else.
5. Leave `lode/` untouched for a review finding. A Lode update is a separate, deliberate change.
6. Run `scripts/check.sh` after the final edit. Follow `.claude/rules/quality-gates.md`.
7. Stop and report when a test failure sits in a file outside the plan and the count passes five. Do not chase a cascade.
8. Report the applied and skipped findings in `## Applied`.

The fix runs in the same context. Never spawn a second review to confirm a fix.

Sparklify mode returns its own exit codes:

- `0`: every finding was applied and `scripts/check.sh` passes.
- `1`: a finding was skipped, or a check fails.
- `2`: a Critical finding remains after the apply phase.

## Report

Use this shape.

```text
# Mr. Sparkle: <target>

Verdict: <Approve | Approve with comments | Request changes>

## Critical and High
- `<file>:<line>`, 🔴 bug: <problem>. <fix>. (found by: <reviewer>, <reviewer>)

## Medium and Low
- `<file>:<line>`, 🟡 risk: <problem>. <fix>.
- `<file>:<line>`, 🔵 nit: <problem>. <fix>.

## Spec Fit
Findings from the spec pass, or "no spec available".

## Simplifications
Findings from ponytail:ponytail-review, or "Lean already".

## Reviewer Notes
- One line per reviewer: what it covered, what it skipped, what failed to run
- Defended: every dropped or downgraded finding
- Excluded: <count> files and the reason

## Not checked
- <a problem class that no reviewer covered, or "None">
```

In sparklify mode, add one more section:

```text
## Applied
- `<file>:<line>`, 🔴 fixed: <what changed>. (from: <reviewer>)
- Not applied: `<file>:<line>`, <finding>. Reason: <reason>.
```

Apply these verdict rules.

- `Request changes`: one or more confirmed Critical or High finding.
- `Approve with comments`: Medium findings only.
- `Approve`: Low findings only, or no findings.

`critical only` filters the report to Critical and High. State the filter in the header.

In review mode, return these exit codes:

- `0`: no findings, or Low findings only.
- `1`: Medium or High findings.
- `2`: a Critical finding.

Sparklify mode returns the codes in [Sparklify Mode](#sparklify-mode).

## Failure Handling

- A reviewer that fails or returns nothing is a gap, not a pass. Name it in Reviewer Notes.
- Never present a partial review as complete.
- When a reviewer slice exceeds its context, split the diff by file and merge the sub-slice findings under the one reviewer name.
- No git, a shallow clone, an empty range, or no matching files: state the condition, then exit with the matching code. See [references/error-handling.md](references/error-handling.md).

## Reference Defects

Report defects in reference files with their evidence. Do not edit reference files during a review.
Include each proposed correction in Reviewer Notes for a separate, approved maintenance change.
Sparklify mode applies code findings only. A reference defect still waits for that separate, approved change.

## References

- [references/review-rubrics.md](references/review-rubrics.md): the review rubric checklists and the test quality rubric
- [references/cross-file-consistency.md](references/cross-file-consistency.md): multi-file consistency rubric
- [references/perf-patterns.md](references/perf-patterns.md): the anti-pattern catalog for `--perf`
- [references/clanker-patterns.md](references/clanker-patterns.md): the AI-slop pattern catalog
- [references/compliance-and-format.md](references/compliance-and-format.md): the build tiebreaker
- [references/error-handling.md](references/error-handling.md): failure paths and exit codes
- [references/implementation.md](references/implementation.md): sub-slicing, component mode, and plan file format
