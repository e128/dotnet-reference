# Wrap-Up

Lode audit, ignore entries, and final verification. Run these last.

## Lode Audit

Run this step only when the target repository has a `lode/` folder. Otherwise skip it and
say so. Correct verified claim errors in place, and change files only under that folder. You
can delegate claim checks and edits under the Working Rules. Review delegated changes against
source before you accept them.

1. Pick the system prompt that defines the Lode method, in this order:
    - `prompts/SystemPrompt.txt` in the target, when it exists. It owns the method for that
      repository.
    - A Lode prompt that the target `CLAUDE.md`, `AGENTS.md`, or `.claude/rules/` names, or
      another `prompts/*lode*` file in the target.
    - A global Lode prompt that the developer names, otherwise. Replace the `{{REPO_NAME}}`
      and `{{REPO_ROOT}}` placeholders with the target folder name and path. Take the method
      rules only, and treat `<target>/lode/` as the Lode root. Never write to a Lode root
      outside the target.
    - When none exists, skip the step and tell the developer.
2. Read that prompt in full. A repository instruction file (`CLAUDE.md`, `.claude/rules/`)
   wins on repository detail. The prompt wins on the method. Report any conflict in one
   line.
3. Orient as the prompt says. Read `lode/lode-map` and `lode/summary`, then the files that
   describe packages, analyzers, architecture tests, pipelines, and agent guidance.
4. Check each claim in those files against the tree that setup left. Setup changes package
   versions, analyzer policy, architecture tests, and the active instruction file, so those
   files are likely stale. Read the source for each claim you verify.
5. Fix each error in place, in the format the prompt requires. Add a file only for knowledge
   that setup created and no file covers. State current facts, not the setup history. Do not
   rewrite untouched prose. Update the Lode files that describe the project layout, packages,
   and analyzers.
6. Run the repository own Lode checks when they exist, such as `scripts/lode-check.sh`, and
   fix what they report.
7. List every Lode file changed, including delegated edits, under `manual_fixes` in the
   manifest. State the claim corrected in one line. Report errors that need a human decision
   and leave them unchanged.

## Ignore Entries

Before Final Verification, add the following to the target `.gitignore` when missing, so
reports stay out of the branch and reruns overwrite them without tracked changes. Check
first, and skip any entry already covered, such as `.claude/tmp` or `.idea`. When all entries
exist, a rerun reports this file as unchanged.

```text
# AI SDLC Readier output
.claude/tmp/
# OS and IDE noise
.DS_Store
.idea/
```

List `.gitignore` as a changed file in the report. When `.DS_Store` or `.idea/` is already
tracked, say so and offer `git rm --cached`. Do not run it.

## Final Verification

Verify the tree as it stands, with the uncommitted setup changes in place.

1. **Snapshot before.** Record `git rev-parse HEAD`, the branch,
   `git status --porcelain=v1 -z --untracked-files=all`, and a hash of `git diff`. Hash each
   untracked file when any exist. Keep snapshot output in the scratchpad. Confirm that
   nothing is staged with `git diff --cached --quiet`, and stop when it exits nonzero. Record
   that existing changes were present.
2. **Architecture tests.** Run every architecture test project recorded by Architecture
   Tests explicitly with the repository test runner (`dotnet test` on the
   `Architecture.Tests` project, with `--solution` or `--project` under MTP). Record the
   command and result. Skip this only when no applicable architecture test project exists,
   and say why. Verify that the boundary cases execute even when setup generated no new
   files.
3. **Build and test the target.** Choose the target again. Include untracked, non-ignored
   projects and solutions in target selection. List any you include, and tell the developer
   to add them to the repository. Run the recorded baseline command contract with its
   configuration and test scope. Keep explicit architecture and setup-added checks even when
   the baseline filter excludes them.
4. **Snapshot after, and compare.** Repeat the process and local Git configuration snapshots
   from the command contract. Report new build servers. A new PID alone proves no ownership.
   Shut down only servers attributable to this run through an allowed command, never shared or
   unrelated servers. Record unknown ownership, blocked cleanup, and unmet safeguards without
   claiming that they passed. Take the same tree snapshot again. Report every difference:
   HEAD, branch, the status output, the diff hash, the untracked-file hashes, or staged
   changes. Stop when any check fails or the comparison shows a change. Report build output
   under `bin/` or `obj/` as a reason to extend `.gitignore`. Preserve the working tree.
5. Record the revision, branch, SDK, target, commands, exit codes, test count, existing
   changes, and any changes during verification. A zero exit from `dotnet test` does not
   prove that tests ran. Confirm that the output reports executed tests, and warn when it does
   not.
