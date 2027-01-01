# Codex Harness
*Updated: 2027-01-01T17:03:03Z*

Codex reads the same portable assets as opencode and Claude Code.
Codex adds a project configuration, a hook map, an execpolicy rule file, and generated custom agents.
This file records the Codex setup and its limits. The shared layout lives in
[Harness Maintenance](harness-maintenance.md).

## Project Trust

Codex loads `.codex/config.toml`, `.codex/hooks.json`, and `.codex/agents/`
only when the project is trusted. Trust lives in `~/.codex/config.toml`, not in
this repository:

```toml
[projects."/path/to/repo"]
trust_level = "trusted"
```

Review and trust the hook definitions once through `/hooks`.
Codex ties hook trust to the definition hash, so a hook edit needs a new review.
Without trust, Codex skips the project hooks and `AGENTS.md` tells the agent to
read the core rules and the shared prompt directly.

## Project Configuration

`.codex/config.toml` sets the permissions profile and the Roslynk MCP server.

```toml
default_permissions = "repo"

[permissions.repo]
extends = ":workspace"

[permissions.repo.filesystem]
"~/.aws" = "deny"
"~/.ssh" = "deny"

[permissions.repo.filesystem.":workspace_roots"]
"." = "write"
"**/.env*" = "deny"

[permissions.repo.network]
enabled = true

[mcp_servers.roslynk]
command = "dotnet"
args = ["tool", "run", "roslynk", "--", "stdio"]
```

The profile matches the opencode read deny list and network access.
`scripts/harness-parity.sh` compares the three MCP configurations.

## Instructions

Codex loads `AGENTS.md` from the repository root.
`rules/` is the canonical rule directory. The `.claude/rules` symlink keeps Claude Code discovery.
`scripts/dotnet-reference-codex.sh` injects `prompts/SystemPrompt.txt` and every
file under `rules/` through the `developer_instructions` config override.
The launcher exports `E128_CODEX_LAUNCHER=1`, so the SessionStart hook skips the
same text and the context does not repeat.
A direct Codex session receives the same text from the SessionStart hook after
the project hooks are trusted.

## Hooks

`.codex/hooks.json` maps Codex events to the shared scripts under `.opencode/hooks/`.

| Event             | Matcher                     | Hook                       |
| ----------------- | --------------------------- | -------------------------- |
| `SessionStart`    | `startup`                   | `session-instructions`     |
| `SessionStart`    | `startup`                   | `init-session`             |
| `UserPromptSubmit`| none                        | `user-prompt-submit`       |
| `PreToolUse`      | `^Bash$`                    | `block-raw-git`            |
| `PreToolUse`      | `^Bash$`                    | `block-raw-commands`       |
| `PreToolUse`      | `^Bash$`                    | `block-denied`             |
| `PreToolUse`      | `^(apply_patch\|Edit\|Write)$` | `block-settings-edit`   |
| `PostToolUse`     | `^(Bash\|apply_patch\|Edit\|Write)$` | `.codex/hooks/post-tool-use` |

`.codex/hooks/post-tool-use` is the only Codex adapter. It translates the
formatted-file reminder to the Codex `additionalContext` output shape and turns
Codex patch paths into the payload that `post-tool-use-memory-sync` reads.
`user-prompt-submit` accepts both the Claude text payload and the Codex JSON
payload.

`stop-failure` has no Codex equivalent, so an interrupted session writes no
automatic handoff on Codex.

## Permissions

Codex keeps the three approval tiers in the same places as the other harnesses.

- The deny tier uses `block-denied`, which reads the Bash deny list from
  `opencode.json`. The file remains the single owner of the list.
- The ask tier for shell commands lives in `.codex/rules/ask.rules` as
  `prefix_rule` entries with `decision = "prompt"`.
- `block-settings-edit` blocks a file edit that targets `opencode.json`,
  `.claude/settings.json`, `.opencode/hooks/`, or `.codex/hooks/`.
  `scripts/permission-parity.sh` fails when an opencode edit ask path is missing
  from the hook. Codex has no ask response for `PreToolUse`, so the block
  message directs the agent to ask the maintainer.
- The permissions profile denies reads of `.aws`, `.ssh`, and `.env` files.

`scripts/permission-parity.sh` compares the opencode, Claude Code, and Codex
permission configuration.

## Skills and Agents

`.agents/skills` is a symbolic link to `.opencode/skills`.
Codex discovers the skill directory from the repository root through that link.
Keep the relative link. A copied directory drifts from the skill source.

`agents/` stays the source of truth for agents.
`scripts/internal/codex-agents.sh sync` writes `.codex/agents/*.toml` from it.
Each TOML file holds `name`, `description`, and `developer_instructions`.
Agent asset links point back to `agents/<name>/`.
Never edit `.codex/agents/` by hand.
Codex and opencode inherit the session permissions for a custom agent, so a
read-only agent stays read-only through its instructions only.

## Launcher

`scripts/dotnet-reference-codex.sh` starts Codex through its `--oss` provider
with Ollama. The default model matches `scripts/dotnet-reference.sh`.
Pass `-m` or `--model` to select another model.
The launcher passes the Lode prompt and core rules as one developer message.

## Limits

- Codex requires project trust and hook trust before the project configuration
  and hooks load.
- Codex has no `StopFailure` event.
- Codex has no ask response in `PreToolUse`, so the settings edit gate blocks
  with a message instead.
- Custom Codex agents inherit the parent permissions and tool set.

## Verification

`scripts/hook-test.sh` tests the shared hooks and the Codex adapters.
`scripts/permission-parity.sh` and `scripts/harness-parity.sh` check the three
harness configurations. `scripts/internal/codex-agents.sh check` verifies the
agent mirror. `scripts/lint-shell.sh` covers the hook and launcher scripts.

## Related

- [Harness Maintenance](harness-maintenance.md): shared rule ownership and
  discovery.
- [opencode Guardrails](opencode-guardrails.md): the opencode hook adapter.
- [Auto Approvals](../../rules/auto-approvals.md): the approval tiers.
- [Roslynk MCP](roslynk-mcp.md): the shared MCP server configuration.
