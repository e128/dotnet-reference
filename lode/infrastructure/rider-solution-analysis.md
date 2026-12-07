# Rider Solution Analysis
*Updated: 2026-12-07T14:50:12Z*

The Claude IDE channel returns the diagnostics of the open file only. A
solution-wide check needs the Rider engine on the command line. The `jb` tool
provides that engine.

## Install

`jb` comes from the `JetBrains.ReSharper.GlobalTools` package.
`scripts/format.sh` already expects it for the cleanup pass.

```sh
dotnet tool install --global JetBrains.ReSharper.GlobalTools
```

A lock in the global tool store can deny the install. Install to a private
tool path with `--tool-path <dir>` instead, then call that path directly.

## Run

```sh
jb inspectcode E128.Reference.slnx --swea -e=ERROR -f=Sarif -o=.claude/tmp/rider-errors.sarif
```

`--swea` turns on solution-wide analysis. `-e=ERROR` keeps the error level.
The report is SARIF, so `jq` reads it:

```sh
jq -r '.runs[].results[] | select(.level=="error") | [.ruleId, .locations[0].physicalLocation.artifactLocation.uri, .locations[0].physicalLocation.region.startLine] | @tsv' .claude/tmp/rider-errors.sarif
```

## What It Finds

The pass reads the same `.editorconfig` rules as the build. It adds the Rider
inspections that the build does not run. A naming rule can fail here and pass
the build, because Rider applies its own naming rules and normalizes acronyms.

`UseCollectionExpression` is one Rider inspection with no build equivalent.
Run this pass after a style change, before you report the IDE clean.

## Related

- [Roslyn Navigator MCP](roslyn-navigator-mcp.md): the semantic server
- [Claude Code Maintenance](claude-code-maintenance.md): harness capability map
