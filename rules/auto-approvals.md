# Action Approval

Apply approval to the action, not its filename, script wrapper, skill, or agent.
A script inherits the approval tier of every action it performs.
Routing and read-before-edit requirements still apply to approved actions.

## Denied Actions

- `git push --force` and `git push -f`
- `git reset --hard`

These actions can destroy shared history or uncommitted work. Do not invoke them through another script or session.

## Confirmation Requirements

Get approval before these actions:

- `gh release create`
- `git clean -fd`, `git rebase`, or other history rewrites
- Editing `.claude/settings.json` or a guardrail hook under `.opencode/hooks/` or `.codex/hooks/`
- An analyzer suppression, including `#pragma`, `[SuppressMessage]`, or a severity downgrade
- Deleting a file outside `lode/`, deleting a significant code block, or changing a public API signature

An explicit `/yeet` invocation runs one push and one PR creation for the current branch.
A bare force push and a branch delete stay denied. A squash push with `--force-with-lease` on the current feature branch is preapproved when the maintainer asks for one.

## Preapproved Actions

These actions need no additional confirmation:

- `git push` and `gh pr create` for the current branch
- `git push --force-with-lease origin <feature-branch>` for a squash the maintainer asked for
- Read-only file, search, and shell calls that follow the routing table
- Formatting fixes, unused `using` removal, namespace declarations, and `using` sorting
- Adding a missing test category trait
- Read-only subagent work
- Scratch writes in the harness scratchpad or `.opencode/tmp/`
- Lode writes and timestamp updates after verification

Delete a Lode file only when it is committed and has no uncommitted changes.
Inside a skill or agent, do not request approval for preapproved calls.
A script that deletes protected content or rewrites history still requires the relevant approval.

## Harness Enforcement

opencode permissions and policies live in `opencode.json` as the primary configuration. Claude Code mirrors the tiers in `.claude/settings.json`. Codex maps the same deny and ask tiers through hooks and `.codex/rules`.
Keep their action tiers in agreement when changing enforcement.
Claude Code evaluates deny, ask, then allow. opencode evaluates permissions in order, with the last match winning.
opencode policies can tighten the permission decision.

The raw-command hooks enforce routing, not every action inside a script.
Script guards must enforce their own branch and failure boundaries.
See [opencode Guardrails](../lode/infrastructure/opencode-guardrails.md) for the mapping and configuration contract.
