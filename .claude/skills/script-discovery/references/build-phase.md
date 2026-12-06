# Build Phase (Phase 5)

*Part of [script-discovery](../SKILL.md). Extracted to reduce SKILL.md size.*

For each of the top N candidates:

## 5a. Create the artifact

Pick the artifact from [Artifact Choice](../SKILL.md) before you write a line. The default is a C# file-based app.

A C# file-based app:

- File: `tools/{name}/Program.cs`, plus one `#:include` file per type. A second type inside `Program.cs` fails RCS1060
- Write JSON with `Utf8JsonWriter`, and accept `--json` and `--help`
- Keep `#:property PublishAot=false` while the tool only runs from this repository. An app a user, a schedule, or a container runs sets `PublishAot`, `PublishSingleFile`, and `OptimizationPreference=Size`
- Add `scripts/{name}.sh` as the wrapper: it forwards every flag and returns the tool's exit code
- See [Tooling Home](../../../../lode/infrastructure/tooling-home.md) for the shape

A bash-only pipeline:

- File: `scripts/{name}.sh` (or `scripts/internal/{name}.sh` if invoked only by skills/agents)
- Must `source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"` and use its helpers (`ok`, `err`, `dim`, etc.)
- Must accept `--json` flag for structured output in agent contexts
- Must accept `--help` flag
- Follow existing `scripts/*.sh` conventions
- Target bash 4.0 or later. `scripts/lib.sh` re-execs under Homebrew Bash when the interpreter is older
- Prefer wrapping existing scripts over reimplementing logic
- See the `bash-patterns` skill for style and structure

## 5b. Wire up keyword shortcut

Add an entry to `.claude/rules/keyword-shortcuts.md` in the appropriate row.

## 5c. Register the hook (only when the script enforces a guardrail)

1. Write the hook under `.claude/hooks/`. It reads the tool payload on stdin,
   exits 2 with a reason on stderr to block, and exits 0 to allow.
2. Register it in `.claude/settings.json` under `hooks`. Editing that file is
   ask-tier, so get approval first. See `.claude/rules/auto-approvals.md`.
3. Add the matching entry to `.opencode/plugins/e128-guardrails/index.ts`.
   See `lode/infrastructure/opencode-guardrails.md`. The CI job named `lint`
   fails when the plugin names a hook script that does not exist.

A script needs no hook when no tool call should be blocked or rewritten.

## 5d. Register the script

If the script is a top-level (non-internal) tool, add a row to
`scripts/README.md`. Then confirm with `scripts/help.sh` and
`scripts/readme-table-diff.sh`.

## 5e. Update affected agents/skills (--scan-skills mode only)

Only run this step when `--scan-skills` was the active mode.

For each agent/skill file that contained the inline pattern identified in
Phase 1b.4:

1. Re-read the file
2. Replace the inline bash block or ad-hoc command chain with a reference
   to the new `scripts/{name}.sh` script
3. Verify the file reads correctly after the edit

## 5f. Final validation

```bash
scripts/lint-shell.sh scripts/{name}.sh
scripts/help.sh | rg {name}        # verify it appears in the catalog
```

Smoke-test each artifact with `--help` and with live data. A file-based app also runs through its wrapper, so the wrapper is what you smoke-test.
