# Report

The report is a local Markdown document plus a machine-readable manifest. Both live in the
target at `.opencode/tmp/repository-setup/`. The folder is git-ignored by the Ignore Entries
step. Write no report outside the target and upload nothing.

Keep one working `manifest.json` in the results folder from Run Order step 0. Each step
appends its record as it finishes. Omit no step. Report a step that did not run with the
status `not run`.

## Manifest Schema

```json
{
  "schema_version": 3,
  "date": "YYYY-MM-DD",
  "repository": "<target path>",
  "revision": "<evaluated commit>",
  "steps": {
    "<step name>": { "status": "passed", "revision": "", "tree_state": "", "history": [], "summary": "", "commands": [], "findings": [], "changed_files": [] }
  },
  "evidence": {
    "manual_work": {
      "manual_fixes": [],
      "package_changes": [],
      "authorized_suppressions": [],
      "decisions": [],
      "unavailable_evidence": []
    },
    "provenance": { "skill_files": [], "notes": [] },
    "report": { "path": "", "generated_at": "", "revision": "" }
  }
}
```

**Step Records.** Record the revision, working-tree state, and setup input snapshot hashes
for each execution, including the commands and results. Before revalidation, append the
preceding step record without its nested `history` to that step `history` array. The active
`revision`, `tree_state`, setup input hashes, commands, and results identify the run that
supports the final status. Record why earlier evidence became stale. Record the baseline
command contract under `steps.baseline`. `status` is one of `passed`, `failed`, `not run`,
`unmeasured`, or `deferred`. Use these step names: `branch`, `baseline`, `maintenance`,
`unused-dependencies`, `nuget`, `analyzers`, `architecture`, `guidance`,
`state-machine-review`, `invariant-analysis`, `unsafe-code-review`, `hardening`,
`props-cleanup`, `pipeline-images`, `dockerfile-cache`, `lode`, `ignore-entries`, and
`final-check`.

**Manual Work.** Record removed, restored, and retained references. Record architecture test
results, human decisions, and state-machine refactors or deferred candidates. Open no work
item for state-machine findings. Include package names and versions. Use an empty array only
when no items are known.

**Provenance.** `skill_files` holds one `{ "path", "sha256" }` entry for each skill file the
run read, such as `SKILL.md`, `guidance.md`, or a step file. Hash each file on first read and
record the value. When a skill file is unavailable or its hash changes after the run starts,
stop before further target edits and ask.

## Product Bug Summary

Deduplicate possible product bugs from all step findings. Use `kind: "product-bug"` for each
record. Include the affected `file:line`, a short description, expected behavior and its
contract evidence, observed behavior or source-based concern, and potential product impact.
Record `verification` as `suspected` or `reproduced`. Use `reproduced` only when a test or
minimal reproduction demonstrates a mismatch with the expected behavior. Include
reproduction inputs, commands, results, and evidence paths when available. When you did not
reproduce the issue or cannot establish expected behavior, say so. Record unresolved
uncertainty and the recommended follow-up. Keep environment and setup-tooling failures
separate from product bugs.

## Markdown Report

Write `report.md` from the manifest. Use these sections, in this order.

1. **Title and snapshot.** Title `AI SDLC Readier Report`. Show the repository, evaluated
   revision, UTC ISO 8601 generation time, and snapshot scope.
2. **Human Review Links.** Put a short list of links to every pending human-review section
   near the top. Link each section that holds a pending item.
3. **Human Review Actions.** Group actions first after the snapshot. Use one action and
   reason per concern, ordered by potential impact. Preserve each related record status,
   location, confidence, and uncertainty. Link each action to its detailed finding.
   Informational suggestions do not become pending actions.
4. **Recorded Results.** Cover every step, including those not run. Show baseline
   revalidation separately from a clean baseline. Show build results separately from test
   results. Separate locally validated pipeline edits from hosted runs that did not execute.
   Use visible status words beside the color, and do not rely on color alone.
5. **Manual Work.** Record manual fixes, decisions, package changes, configuration, changed
   files, frozen input hashes, and source drift. Historical untracked-file lists are not
   current commit instructions.
6. **Evidence and Provenance.** Record the skill file hashes, commands, and raw evidence
   paths under the results folder. Keep limitations beside the claims that they qualify.
7. **Hardening Audit.** Show the eight areas with the examined and unexamined scope of
   each. List each recommendation with its evidence, problem, technique, effort, and
   verification. End with the prioritized roadmap.
8. **Findings.** Show the unsafe-code correctness and anti-pattern groups, state-machine
   records, and invariant records. Label each unsafe-code finding with human review status
   pending. State the examined and unexamined scope. Cap a displayed list or table at 50
   entries and name the omitted count and its evidence location.
9. **Product Bug Summary.** End with reproduced and suspected product bugs in separate
   groups, including contracts, source observations, impact, evidence, uncertainty, and
   follow-up. With none found, state the examined scope rather than claiming that the
   product is bug-free.

Use plain Markdown. Do not embed a custom HTML viewer or a brand theme. Keep limitation
statements next to their claims.

## Publication

Write the report and manifest locally. Do not upload raw evidence, tokens, credentials,
personal information, or unnecessary raw logs. Local paths are plain reference text. Copy
the working manifest to `.opencode/tmp/repository-setup/manifest.json`.

## Final Response

Give the developer the report path, the manifest path, the final check results, and the
report limits. Leave repository changes uncommitted.

End the final response with a **Product Bug Summary**: counts of reproduced and suspected
bugs and up to five impact-prioritized findings with verification labels and `file:line`.
Link complete findings and evidence. When setup stops before the report, summarize known
findings and point to the working manifest.
