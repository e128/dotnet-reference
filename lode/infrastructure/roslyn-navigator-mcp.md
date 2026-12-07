# Roslyn Navigator MCP
*Updated: 2026-12-07T18:02:01Z*

The `cwm-roslyn-navigator` .NET tool serves a Model Context Protocol server.
It loads the solution with Roslyn and answers structural questions about the
code. It is a local stdio server. It is configured for both harnesses.

## Install

The tool is a repository-local .NET tool. The manifest is `dotnet-tools.json`
at the repository root.

```sh
dotnet tool restore
```

To install the tool after a clone, run `dotnet tool restore`. That command
reads the manifest and installs the pinned version. `dotnet tool run` also
restores a missing tool before it starts the process.

To change the pinned version, run:

```sh
dotnet tool update cwm.roslynnavigator
```

`dotnet tool install` fails once the manifest already names the tool.

The package targets `net10.0` and its runtime config sets no `rollForward`
policy. The repository pins a .NET 11 SDK in `global.json`, so the tool needs
major-version roll forward to start. The manifest entry sets
`"rollForward": true`, and `dotnet tool run` turns that into
`--roll-forward Major` for the host. Without the setting the process exits
before the stdio handshake, and the client reports `CONNECTION_CLOSED`.

Prove the setting reaches the host with a host trace:

```sh
COREHOST_TRACE=1 COREHOST_TRACEFILE=trace.txt dotnet tool run cwm-roslyn-navigator -- --help
```

The trace reports `version_compatibility_range=major`. A `minor` value means
the manifest setting is missing.

## Configuration

Both configuration files name the same command. The command starts the server
on standard input and output.

```text
dotnet tool run cwm-roslyn-navigator -- --solution .
```

The `--solution .` argument makes the server discover the solution file in the
working directory. The repository has `E128.Reference.slnx`.

| Harness     | File            | Key           |
| ----------- | --------------- | ------------- |
| opencode v2 | `opencode.json` | `mcp.servers` |
| Claude Code | `.mcp.json`     | `mcpServers`  |

opencode v2 entry:

```jsonc
{
  "mcp": {
    "servers": {
      "cwm-roslyn-navigator": {
        "type": "local",
        "command": ["dotnet", "tool", "run", "cwm-roslyn-navigator", "--", "--solution", "."]
      }
    }
  }
}
```

The working directory defaults to the workspace root. Keep it unset. A fixed
working directory breaks solution discovery for a worktree.

Claude Code asks for approval before it starts a server from `.mcp.json`.
The approval is stored per machine, so the prompt appears once. Approve every
project server with `enableAllProjectMcpServers` in
`.claude/settings.local.json`. That file is not tracked. Set
`enabledMcpjsonServers` instead to approve named servers only.

## Tools

The server exposes read-only tools. They cover project graph reads, symbol
lookup, caller and reference search, type hierarchy, public API, symbol source,
file outline, dead code, circular dependencies, diagnostics, NuGet packages,
endpoint maps, dependency injection registrations, anti-pattern detection, and a
heuristic test coverage map. They also resolve stack traces, analyze change
impact, preview renames, report the symbol at a file position, report workspace
health, and report token savings. Read `get_project_graph` first. It confirms
that the workspace loaded the expected solution.

`find_symbol` matches an exact name by default. Set `match` to `prefix`,
`camelhump`, or `substring` for a partial name. Every symbol tool accepts a
`SymbolId` as well as a bare, type-qualified, or fully qualified name.

The server returns `TotalFound` and `Truncated` when a result set is capped.
Re-query with a higher `maxResults`, or follow `NextOffset`, when more rows
follow. A response over 30,000 characters switches to a compact form unless
`format` overrides it.

## Load Cache

The server caches each load under `~/Library/Caches/cwm-roslyn-navigator` on
macOS. A later start restores that cache and confirms it with MSBuild in the
background. The cache is used only when the solution, project files, shared
build files, and restore inputs still match. Delete the directory to clear it,
or pass `--no-load-cache` to skip it.

## Multiple Solutions

The `--solution` argument is repeatable, and `--all-solutions` loads every
solution under a directory. A shared project loads once across solutions. This
repository has one solution, so it does not need either flag.

## Verification

```sh
dotnet tool list
opencode mcp list
```

A healthy server reports `connected`. Call `get_project_graph` and confirm the
project list matches `E128.Reference.slnx`.

## Failure Modes

- A missing tool manifest fails `dotnet tool run`. Run `dotnet tool restore`.
- A missing solution file fails workspace load. Pass the solution path instead
  of `.`.
- A stale manifest loads an old tool. Reinstall the tool in the repository.
- The client reports `CONNECTION_CLOSED` when the host cannot roll the .NET 10
  target forward. Set `"rollForward": true` on the manifest entry, then
  reconnect.
- The tool writes log messages to standard error. The MCP client keeps them out
  of the model context.
- `get_diagnostics` reports a compiler error in a file that uses a C# form the
  bundled Roslyn does not understand. A `union` declaration is one such form.
  The tool carries its own Roslyn, and that Roslyn can lag the SDK. Treat
  `dotnet build` as the authority for the reported file.
- The read also reports CS0051 for a public type that takes an internal type
  from a friend assembly. `WebAppTests` takes `WebApplicationFactory<Program>`,
  where `Program` is internal and the Web project grants `InternalsVisibleTo`
  to the test assembly. The build honors the grant and compiles clean.

## See Also

- [claude-code-maintenance.md](claude-code-maintenance.md): harness capability map
- [opencode-guardrails.md](opencode-guardrails.md): opencode plugin and hook contracts
