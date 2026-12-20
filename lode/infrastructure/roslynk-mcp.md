# Roslynk MCP
*Updated: 2026-12-20T17:41:56Z*

Roslynk is the repository-local Roslyn MCP server. It loads `E128.Reference.slnx`
with Roslyn and answers semantic questions over stdio. All three harnesses start
it with the same command.

## Install

The pinned tool lives in `dotnet-tools.json` at the repository root.

```sh
dotnet tool restore
```

`dotnet tool restore` reads the manifest and installs the pinned version.
`dotnet tool run` also restores a missing tool before it starts the process.

To change the pinned version, run:

```sh
dotnet tool update roslynk
```

`dotnet tool install` fails once the manifest already names the tool.

Roslynk targets .NET 11. The repository pins the matching SDK in `global.json`.

## Configuration

All three configuration files name the same command.

```text
dotnet tool run roslynk -- stdio
```

The `stdio` verb starts the shared HTTP daemon on `127.0.0.1:6502` when none
runs. It then bridges the MCP session through that daemon.

| Harness     | File               | Key                    |
| ----------- | ------------------ | ---------------------- |
| opencode v2 | `opencode.json`    | `mcp.servers`          |
| Claude Code | `.mcp.json`        | `mcpServers`           |
| Codex       | `.codex/config.toml` | `mcp_servers.roslynk` |

opencode v2 entry:

```jsonc
{
  "mcp": {
    "servers": {
      "roslynk": {
        "type": "local",
        "command": ["dotnet", "tool", "run", "roslynk", "--", "stdio"]
      }
    }
  }
}
```

The working directory defaults to the workspace root. Keep it unset. A fixed
working directory breaks the tool manifest lookup in a worktree.

Codex entry:

```toml
[mcp_servers.roslynk]
command = "dotnet"
args = ["tool", "run", "roslynk", "--", "stdio"]
```

Claude Code asks for approval before it starts a server from `.mcp.json`.
The approval is stored per machine, so the prompt appears once. Approve every
project server with `enableAllProjectMcpServers` in `.claude/settings.local.json`.
That file is not tracked. Set `enabledMcpjsonServers` instead to approve named
servers only.

## Skill and Agents

`.claude/skills/roslynk/SKILL.md` owns the tool routing guidance. All three
harnesses load that skill path. Codex loads it through the `.agents/skills` link.

These agents list `mcp__roslynk__*` tools in their frontmatter:

- `refactoring-specialist`
- `naming-migrate`
- `fill-test-gaps`
- `sme-researcher`
- `hardening-auditor`

Add the needed `mcp__roslynk__*` tool names to the frontmatter when another agent
needs semantic access. Run `scripts/internal/opencode-agents.sh sync` and
`scripts/internal/codex-agents.sh sync` after an agent definition change.

## Lifecycle

Call `open_solution` with the absolute path to `E128.Reference.slnx`. The call
returns a `solutionId` that every later call needs. The call is idempotent.

Do not call `reload_solution` without a user request. A file watcher applies
edits to C#, Razor, and generator input files.

`get_solution_status` lists the loaded solutions, load progress, load
diagnostics, and watcher diagnostics. A load diagnostic names a failed project
or a missing generator. A watcher diagnostic means disk edits may not reach the
server. Retry a call that returns `error=Indexing` after a short wait.

## Tool Routing

| Question | Tools |
| --- | --- |
| Find a type or member | `search_symbols`, `get_symbol`, `get_members` |
| Read a declaration | `get_symbol_body` |
| Find uses or callers | `find_references`, `find_implementations`, `get_callers`, `get_callees` |
| Map inheritance | `get_type_hierarchy` |
| Check compiler errors | `get_diagnostics` |
| Inspect reads and writes | `find_reads`, `find_writes` |
| Apply a semantic edit | `rename_symbol`, `rename_parameter`, `change_signature`, `extract_method` |
| Apply a Roslyn action | `get_code_actions`, `apply_code_action`, `apply_code_fix` |
| Batch independent reads | `multi_query` |

Use standard file tools for diffs, line-range reads, and non-code files.
Use `dotnet build` as the final gate and as the authority on SDK syntax that
Roslynk's bundled Roslyn does not understand. A union declaration is one case.

## Load Cache and Logs

The daemon logs to `Roslynk/daemon.log` under the local application-data
folder. It caches compiler arguments under `Roslynk/CompilerArguments`.

The daemon reuses a matching daemon across sessions. The stdio bridge checks
the daemon version and replaces a mismatch before it pipes the session.

## Verification

```sh
dotnet tool list --local
```

The list shows `roslynk` and its pinned version. Call `open_solution` with the
absolute solution path, then call `get_solution_status`. Confirm the loaded
project list matches `E128.Reference.slnx`.

## Failure Modes

- A missing tool manifest fails `dotnet tool run`. Run `dotnet tool restore`.
- A missing solution file fails the load. Pass the absolute solution path.
- A client reports `CONNECTION_CLOSED` when the daemon cannot start. Check the
  daemon log and the loopback port.
- `get_diagnostics` can report a compiler error for new C# syntax that the
  bundled Roslyn lags. `dotnet build` is the authority.
- The tool writes log messages to standard error. The MCP client keeps them out
  of the model context.

## See Also

- [claude-code-maintenance.md](claude-code-maintenance.md): harness capability map
- [opencode-guardrails.md](opencode-guardrails.md): opencode plugin and hook contracts
- [shell-authoring.md](shell-authoring.md): tool prerequisites
