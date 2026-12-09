# Instruction File Maintenance
*Updated: 2026-12-09T14:29:12Z*

`AGENTS.md` and `CLAUDE.md` are a memory of failures. A line earns a place only
when a model failed once and the line stops the repeat. This file owns the
maintenance method. The rule ownership list and the portable-versus-Claude-only map
live in [claude-code-maintenance.md](claude-code-maintenance.md).

## Rules

- One line, one failure. State what broke and what to do instead.
- Put the evidence in brackets at the end of the line.
- Give no background and no philosophy.
- Edit the file from evidence, never from memory. When a model fails, fix the
  file before you fix the code.
- Read the file at the start of every session. Keep it as short as the rules
  allow.

```text
[ran tests from the wrong dir, PR #212]
```

## Discovery Beats Restatement

A route list in the always-loaded tier changes behavior without changing
quality. A measured ablation on 2026-12-04 compared the full tier, a tier
without the two routing files, and a tier with only `AGENTS.md` plus
`CLAUDE.md`. Three replicates per condition, one analyzer task, probes on the
diff. Every replicate in all three conditions scored the maximum.

The full tier used routes that appear only in the routing files in all three
replicates. The two smaller tiers each used one such route in one replicate.
So the table does teach routes. The taught routes were auxiliary tooling
(`build-budget.sh`, `readme-audit.sh`), and they added turns. The root-only
tier needed the fewest turns at the median.

Read the result as: a route table buys discovery of optional helpers, and the
task outcome does not depend on those helpers.

The tier therefore holds no command routing table. `keyword-shortcuts.md`
stays, because a user phrase to intent map has no mechanical substitute.

Apply these rules when the tier grows:

- Keep a route out of the tier when a hook enforces it. The hook message is the
  instruction, and it arrives when the command is wrong.
- Keep a route out of the tier when `scripts/help.sh` or `scripts/README.md`
  already lists it. One `ls scripts` costs less than a maintained copy.
- Put a rule in a check, not in prose, when a check can decide it.
  `scripts/prose-gate.sh` and `scripts/hook-test.sh` show the pattern.
- Give each rule one owner. `scripts/prose-gate.sh` reports every run of eight
  words that repeats across two tier files, so a copied rule surfaces at once.
  Replace a copy with the path of the owner and one line that names the rule.
  The scan skips a window that holds a file name, because a repeated pointer
  costs nothing.
- The tier has a line budget. `scripts/check.sh` runs
  `prose-gate.sh --max-lines 530`, so a new line needs a deletion or a
  deliberate budget change.

## Passes

1. **Collect.** Read logs, PR comments, and chat history. List every moment a
   model went wrong. Write one line per failure with the evidence path. Write
   no file yet.
2. **Distill.** Turn each failure into one instruction a model can follow
   without context. Merge duplicates. Drop what happened once and cannot
   happen again.
3. **Structure.** Order lines by how early a session needs them: run commands,
   tests, lint, untouched areas, style, project traps. Keep a three-line
   header: what the repo is, how to verify a change, where to look first.
4. **Prune.** Read the file as a model would at the start of a session. Cut
   every line that does not change a decision. Cut the oldest failures first,
   not the newest.
5. **Test.** Open a fresh session with the file and nothing else. Run the
   task. Strengthen a line behind every repeated failure. Mark a never-needed
   line as a deletion candidate.
6. **Handoff.** Report changes and verification. Commit only when requested.
   Retire a requirement only after verification shows that it is obsolete.
   Keep safety and product constraints until their owners authorize a change.

## Stop Condition

Stop when a fresh session completes the task with zero repeated failures.

## Related

- [claude-code-maintenance.md](claude-code-maintenance.md): rule ownership and
  the portable-versus-Claude-only map.
