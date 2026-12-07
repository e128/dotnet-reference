# Rider Solution Analysis
*Updated: 2026-12-07T18:02:01Z*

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

## Known False Errors

`jb inspectcode` reads its own C# parser, and that parser can lag the SDK
compiler. Two error families appear on a clean build, and neither is a defect.

- **Union syntax.** Rider reports `Unexpected token` on the `union`
  declaration in `GreetingResult.cs`. It reports `Cannot resolve symbol` at
  every use, and `CS8509` and `IDE0072` on every union switch. The Rider parser
  predates the union syntax, so no case arm resolves.
- **A `params` array argument to a generic method.** Rider reports that
  `Microsoft.CodeAnalysis.CSharp.SyntaxKind[]` "must be a non-nullable value
  type" at each `RegisterSyntaxNodeAction(..., syntaxKinds)` call in
  `MetadataTypes.cs`. The compiler infers `TLanguageKindEnum` as `SyntaxKind`
  and accepts the call. The analyzer project builds with zero errors at the
  5.9 base pin and at a 5.12 pin.

`dotnet build` is the authority for both families. Do not change the source,
add a suppression, or lower a gate to clear one. Recheck after a Rider update.

## Related

- [Roslyn Navigator MCP](roslyn-navigator-mcp.md): the semantic server
- [Claude Code Maintenance](claude-code-maintenance.md): harness capability map
