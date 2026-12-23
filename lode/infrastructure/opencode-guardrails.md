# opencode v2 Guardrail Parity
*Updated: 2026-12-23T20:10:00Z*

Claude Code enforces guardrails through hook scripts under `.claude/hooks/`.
opencode v2 has no hook file. Its plugin API carries the same interception.
This file records the mapping and the current coverage.

The capability map lives in
[claude-code-maintenance.md](claude-code-maintenance.md). The approval policy
lives in `.claude/rules/auto-approvals.md`. The script contracts that these guardrails protect live in `scripts/README.md`.

## Plugin Location

`.opencode/plugins/e128-guardrails/index.ts` loads with no config entry.
opencode discovers the directory automatically.

The plugin exports a plain object with `id` and `setup`. It needs no import
from `@opencode/plugin`, so the repo tracks no plugin package manifest and no
`node_modules`. `.opencode/.gitignore` ignores the local runtime install files.

## Single Source of Truth

The plugin never restates a guardrail rule. It builds the Claude Code hook JSON
payload and runs the existing script:

```ts
spawnSync("bash", [join(root, ".claude", "hooks", name)], {
  input: JSON.stringify({ tool_name: "Bash", tool_input: { command } }),
  encoding: "utf8",
  cwd: root,
  timeout: 5000,
})
```

A hook blocks by exiting with status 2 and writing the reason to stderr. A
status of null means a signal or a timeout. The plugin treats that as no
verdict rather than as a block.

The CI job named `lint` fails when the plugin names a hook script that does
not exist. A renamed script cannot silently disable a guardrail.

## Blocking Guardrails

| Hook                 | Permission | Tool   | Rule family                          |
| -------------------- | ---------- | ------ | ------------------------------------ |
| `block-raw-git`      | `shell`    | `Bash` | Raw git commands                     |
| `block-raw-commands` | `shell`    | `Bash` | Raw build, test, and search commands |
| `block-denied`       | `shell`    | `Bash` | Deny list in any common spelling     |
| `block-sleep-poll`   | `shell`    | `Bash` | Sleep polling waits                  |

`block-raw-git` blocks a raw `commit`, `status`, and `log --oneline`. It also
blocks a push to the default branch, a `+refspec`, `--all`, and `--mirror`.
`block-sleep-poll` blocks a segment whose first command word is `sleep`. It
points to a background task notice, `scripts/loop.sh --pid PID`, or
`scripts/loop.sh --process PATTERN`. See [wait-loop.md](wait-loop.md).
`block-raw-commands` blocks raw `dotnet`, a Python interpreter in any spelling
(`python3.12`, `uv run python`, `pipx run`), `perl -i`, shell `-c`,
recursive `grep`, `find -delete`, `sed -i`, and command substitution. It
blocks `gh pr merge --admin`, a mutating `gh api` call on a ruleset, and a
`gh pr create` or `gh pr edit` body with an email address or tool attribution.
It also blocks any token that names `.claude/settings.json`, so a shell
redirect cannot skip the approval tier.
`block-denied` folds an alternate spelling into the deny-list form before the
glob match: no wrapper or `VAR=value` prefix, a bare command name, no git
global option, `--opt=value` split, and `rm -r -f`, `git checkout .`,
`gh api -XDELETE`, and a late `--force` or `--hard` folded. A native deny rule
matches the literal glob only, so every harness runs this hook.
All three source `hook-segments.sh`. It splits a chained command into segments,
so each part is checked, and `hook_skip_wrappers` finds the real command word. Parentheses also separate the parts. Both fail closed when `jq` or the payload is missing.
Blocking the tool call on a guard fault is deliberate: a silent pass would
disable the gate.

## Nonblocking Guardrails

| Hook                          | opencode hook                   | Effect                                 |
| ----------------------------- | ------------------------------- | -------------------------------------- |
| `post-tool-use-memory-sync`   | `tool.hook` after a write       | The script writes the event log itself |
| `post-format-reread-reminder` | `tool.hook` after a shell call  | Stores a one-shot reminder string      |
| `post-edit-check`             | `tool.hook` after a write/edit  | Stores the edit-time check hits        |
| `init-session`                | `session.hook` on context       | Pushes stdout into the system prompt   |

`init-session` runs once per session ID. A later context call in the same
session skips it, so a long session does not re-inject the block on every
request.

## Unmapped Hooks

| Hook                        | Reason                                                                              |
| --------------------------- | ----------------------------------------------------------------------------------- |
| `validate-agent-frontmatter` | The hook mode only warns. Its `--strict --all` gate mode covers every harness |
| `user-prompt-submit`         | The script reads raw prompt text and JSON from the same stdin, so its context hint never fires |
| `stop-failure`               | opencode v2 has no stop failure event                                              |
| `block-settings-edit`        | Claude Code and opencode use their native ask tier. Codex runs this hook           |
| `session-instructions`       | Claude Code and opencode load the instructions natively. Codex runs this hook      |

`stop-violations` and the `violation-scan.sh` script it called are deleted. Each
pattern the scan matched has an E128 analyzer owner.

`pre-tool-use-guard` is deleted. A hard block carries no approval path. The
`ask` rule on `Edit(.claude/settings.json)` gates the file on Claude Code and
opencode, and `block-raw-commands` blocks a shell edit. The `block-settings-edit`
hook carries the same barrier to Codex. See [Codex Harness](codex-harness.md).

## Permission Hook Contract

- The hook runs for `allow` and `ask` decisions.
- An explicit configured `deny` is final and skips the hook.
- The hook may change `effect` to `allow`, `ask`, or `deny`.
- `message` becomes the denial reason.
- Hooks run in plugin registration order, so a later hook sees earlier changes.

The base policy of opencode allows every action, so the plugin hook runs on
every shell and edit call. Each blocker spawns one short bash process. The cost
stays far below one model round trip.

## Shell Hook Contract

`ctx.shell.hook("create.before")` edits the command, the working directory, the
timeout, the executable, and the environment before the shell runs. It cannot
stop the command. Use a permission hook to block.

## Approval Parity

`.claude/rules/auto-approvals.md` owns the policy. Claude Code and opencode
enforce the same three tiers in their own syntax:

| Tier | Claude Code        | opencode                           |
| ---- | ------------------ | ---------------------------------- |
| auto | `permissions.allow` | base policy of allow              |
| ask  | `permissions.ask`  | `permissions` with `effect` of ask |
| deny | `permissions.deny` | `policies` with `tool.use`         |

Claude Code evaluates deny, then ask, then allow. opencode evaluates the array
in order and the last match wins. A `git push --force` command matches the deny
rule in both configurations. The deny rule wins on both. The opencode deny list
mirrors every Claude deny entry: 17 shell patterns and 3 read paths.
`scripts/permission-parity.sh` compares both tiers on Claude Code and opencode
and checks the Codex permission mapping. It fails on a gap.

The base posture differs by design. Claude Code asks before it runs an unlisted
Bash command. opencode allows every action by default. Closing that gap on
opencode means enumerating every shell pattern, which costs more than it
returns.

## Model Selection

The repo `opencode.json` sets the project default model. The global config
file `~/.config/opencode/opencode.json` sets a machine default. Project config
wins. A one-off `opencode run --model provider/model` overrides both.

## Invariants

- Each script under `.claude/hooks/` stays the only copy of a guardrail decision.
- A plugin reads the decision from the hook script or from the rule file. It
  never restates the rule in TypeScript.
- A guardrail never edits files. It denies, asks, or injects text.
- Every new Claude Code hook needs a line in a table above.

## Lessons

- A missing harness feature is not a missing capability. Check the plugin API
  before a lode file records a gap.
- A lode claim that names a harness limitation needs a documentation
  citation. This file replaced an uncited claim that opencode has no hook
  system.
- Verify a guardrail by tripping it. A guardrail that blocks the test that
  exercises it is the strongest proof available.
- A drift check needs a test that uses the same character set as the real
  input. An injected uppercase letter can pass a lowercase pattern.
- Read a guardrail script in full before documenting it. A partial read hid
  the `python3` rule until the plugin blocked a command during verification.
- A hard block on `.claude/settings.json` carries no approval path. The file is
  gated by the `ask` rule on `Edit(.claude/settings.json)` in Claude Code and
  opencode. Codex uses `block-settings-edit`.
- A shell redirect bypasses an edit rule. `block-raw-commands` blocks any
  segment that names `.claude/settings.json`, so a shell edit cannot skip the
  ask tier.