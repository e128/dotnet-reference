---
name: sparklify
description: >
  Review and fix in one pass. Runs the mr-sparkle union review on the same target,
  then applies every confirmed finding without another prompt. Use when asked for
  "/sparklify", "sparklify", "review and fix", or "review then fix everything".
argument-hint: "[PR number | PR URL | branch | days N | commits N | path] [--perf] [--test-quality] [critical only]"
user-invocable: true
---

# Sparklify

Sparklify is the fix mode of `mr-sparkle`: one union review, then every confirmed finding is applied.

1. Invoke the `mr-sparkle` skill with the arguments you received and `--fix` appended.
2. Pass the arguments unchanged. Add no target, flag, or reviewer of your own.
3. Follow that skill in full. It owns target resolution, the reviewer roster, the report, and the apply phase.

Never run a second review. Never apply a finding that the review did not confirm.

The mode contract, scope, verification step, and exit codes live in
[../mr-sparkle/SKILL.md](../mr-sparkle/SKILL.md) (Sparklify Mode).
