# Harness Maintenance
*Updated: 2026-12-31T15:32:38Z*

## Instruction Loads

`AGENTS.md` owns portable session policy and task-reference pointers.
`CLAUDE.md` imports it with `@AGENTS.md`. It adds Claude Code mechanics and the TDD regression tracking commands.
Codex and opencode load `AGENTS.md` natively.
`rules/` is the canonical rule directory. `.claude/rules` is a relative symlink to `../rules`, so Claude Code discovers the same files without a second copy.
Claude Code loads every markdown file under `.claude/rules/` at startup.
opencode loads `rules/*.md` through the `instructions` glob in `opencode.json`.
The Codex launcher injects `prompts/SystemPrompt.txt` and every file under `rules/` as
`developer_instructions`. The Codex SessionStart hook does the same for a
direct Codex session. See [Codex Harness](codex-harness.md).

The core rule directory contains policy needed before an action: routing, approval, verification, privacy, and writing constraints.
Task-specific reference lives outside that directory. Read it when the condition in `AGENTS.md` applies.
All three harnesses follow the same pointers. Adding an import or splitting a rule file does not reduce loaded text.
`AGENTS.md` links every rule file.
`scripts/harness-parity.sh` checks that `rules/` is a real directory, that `.claude/rules` points to `../rules`, and that every rule file has a pointer.

Claude Code supports `paths` frontmatter for path-scoped rules.
Do not assume opencode applies that frontmatter when loading its instruction glob.
This repository keeps its rules always loaded on all three harnesses and uses explicit reference pointers for task references.

Claude Code can read `AGENTS.md` directly when no applicable Claude instruction file exists.
The explicit import remains the entry point because `CLAUDE.md` also carries Claude-only mechanics.
See [Claude Code Memory](https://code.claude.com/docs/en/memory) for import and loading behavior.

## Rule Ownership

Each requirement has one owner. Entry points link to the owner instead of copying its detailed contract.

- `AGENTS.md`: session startup, task pointers, test execution order, supported targets, design questions, and git workflow.
- `CLAUDE.md`: `AskUserQuestion`, project configuration placement, Claude hook locations, and TDD regression tracking commands.
- `rules/keyword-shortcuts.md`: user phrase to script triggers.
- `rules/auto-approvals.md`: action approval and harness permission precedence.
- `rules/quality-gates.md`: format, build, tests, shell checks, suppression approval, and nullable diagnostics.
- `rules/read-before-edit.md`: file-read requirements and invalidation triggers.
- `rules/token-efficiency.md`: result reuse and context economy.
- `rules/writing-style.md`: artifact prose and self-lint.
- `rules/security.md`: configuration boundaries, pooled-buffer handling, and repository privacy.
- `rules/common-gotchas.md`: file tools, path casing, Bash selection, local data, terminal output, Markdown tables, and working files.
- `rules/agent-vs-skill-routing.md`: invocation, agent definitions, and generated mirrors.

`prompts/SystemPrompt.txt` owns the shared Lode method and its bootstrap conventions.
Its Lode-writing subset deliberately repeats the prose and privacy floor needed before repository instructions exist.
Keep that subset consistent with the core rules. Do not remove it merely as duplication.

## Task Reference Ownership

The `AGENTS.md` task pointers select these references.
Its Automatic Defect Repair section owns the improvement loop for every task.
It governs in-scope analyzer repairs, code fixes, and candidate capture.
Public-contract changes, suppressions, permission changes, destructive operations, and external actions keep their existing approval rules.
The review-to-rule method lives in [Code Generation Quality](code-generation-quality.md).
Its Codebase Gardening section owns the recurring weed sweep.
The sweep lists the weeds, waits for approval, and fixes them in one pull request.
Each fix becomes a rule.
The deep pass over the eight hardening areas belongs to the `hardening-auditor` agent in `.claude/agents/hardening-auditor.md`.

- `lode/practices.md`: design principles, module ownership, interface depth, and chat style.
- `lode/dotnet/csharp-conventions.md`: C# idioms, time and HTTP contracts, async rules, and reuse searches.
- `lode/dotnet/testing.md`: test authoring, runner configuration, SDK checks, and test investigations.
- `lode/dotnet/analyzers/authoring.md`: registration, analysis APIs, generated code, code fixes, and test snippets.
- `lode/dotnet/analyzers/summary.md`: analyzer architecture.
- `lode/dotnet/analyzer-candidates/index.md`, `catalog.md`, and `skipped-decisions.md`: candidate queue, shipped rules, and skipped shapes.
- `lode/infrastructure/shell-authoring.md`: tool prerequisites and shell-authoring verification.
- `lode/infrastructure/tooling-home.md`: the automation tier order, the native AOT publish rule, and the ban on Rust and Go tooling.
- `lode/infrastructure/shipping.md`: shipping-script branch guards, verification order, and unpushed-commit handling.
- `lode/infrastructure/tdd-regression-tracking.md`: TDD regression tracking and failure attribution.
- `lode/infrastructure/claude-code-maintenance.md`: instruction and harness changes.

The setup guidance has no separate file or import.
Its design questions and implicit-state-machine rule live in `AGENTS.md`.
Its module rules live in `lode/practices.md`. The Dangerous Operations section in setup guidance is excluded.

## Harness-Specific Assets

Portable assets are `AGENTS.md`, `rules/`, the `.claude/rules` symlink, scripts, Lode references, and the shared prompt.
These assets use ordinary markdown or Bash contracts.

Claude Code assets are `CLAUDE.md`, `.claude/hooks/`, and `.claude/settings.json`.
opencode assets are `opencode.json`, `.opencode/plugins/`, and the generated agent trees.
Codex assets are `.codex/config.toml`, `.codex/hooks.json`, `.codex/rules/`, the generated `.codex/agents/` tree, and the `.agents/skills` link.
Do not move a portable rule into a harness-only asset.

Claude Code reads project skills from `.claude/skills/`.
opencode reads that compatibility path as well as its native skill paths.
Codex reads `.agents/skills/`, which links to `.claude/skills/`.

## Agent Mirrors

`.claude/agents/` is the source of truth.
`scripts/internal/opencode-agents.sh sync` generates `.opencode/agents/` and `.opencode/agent-assets/`.
`scripts/internal/codex-agents.sh sync` generates `.codex/agents/` as TOML files.
`/yeet` runs both syncs when agent sources change.
Never hand-edit the generated trees.

opencode discovers its agent directory recursively. Keep non-agent assets in the generated asset tree, not inside `agents/`.
Its agent frontmatter uses an ordered `permissions` array. The mirror translates the source permissions into that format.
Codex custom agents hold `name`, `description`, and `developer_instructions`.
They inherit the parent permissions and tool set.
Definitions inherit the session model rather than pinning a model or version.

## Enforcement

Instruction text supplies context. Hooks and script guards enforce operations.
`.claude/hooks/block-raw-git` and `block-raw-commands` enforce the routing contract.
`.claude/hooks/block-sleep-poll` denies sleep polling and names the wait
replacement. See [wait-loop.md](wait-loop.md).
All three source `.claude/hooks/hook-segments.sh` and fail closed on a malformed
payload. `scripts/hook-test.sh` drives all three, including every known bypass.
It also drives every other hook file and fails when a hook file has no case.
A hook that reads the working tree or writes a file runs in a throwaway
sandbox under `.claude/tmp/hook-test/`.
The opencode guardrail plugin invokes the same hook scripts.
The Codex hooks file invokes the same hook scripts through its adapters.
`hook-test.sh` also checks that every hook the guardrail plugin and the Codex
hooks file name exists.
A wrapper path does not authorize a push, history rewrite, or protected deletion.

`.claude/hooks/post-edit-check` runs after an `Edit`, `MultiEdit`, or `Write`
call. It checks the edited file only: a non-doc comment above the baseline in
`src/`, the 250-line limit and the timestamp line in `lode/`, and the style
lint on the instruction tier. A hit returns as additional context and never
blocks. Codex runs it through `.codex/hooks/post-tool-use`, and opencode
through the guardrail plugin.

`validate-agent-frontmatter --strict --all` checks every agent and skill: the
required fields, a skill name that matches its directory, no `model:` pin, and
no `effort:` field outside the `EFFORT_ALLOWED` list. It exits 1 on a finding.
The hook mode on a commit only warns.

`.claude/hooks/post-format-reread-reminder` fires only when the command runs a
format, check, CI, or ship script. A script filename passed as a search argument
does not fire it, so a repository search stays quiet.

Claude Code evaluates deny, ask, then allow.
opencode evaluates permissions in order and uses the last match. Its policies can tighten that result.
Codex uses a permissions profile, a `block-denied` hook for the deny list,
`ask.rules` for the shell ask tier, and `block-settings-edit` for the settings
file gate.
The approval owner is `rules/auto-approvals.md`.
`scripts/permission-parity.sh` compares all three harnesses.
`scripts/harness-parity.sh` compares the instruction, MCP, skill, and launcher
setup.
See [opencode Guardrails](opencode-guardrails.md) and
[Codex Harness](codex-harness.md) for tool interception and permission mapping.

## Claude Code Permission Gates

Claude Code uses native permission rules to request approval for edits to `.claude/settings.json`.
`Edit(path)` rules cover Edit and Write tools. Shell commands need separate permission checks.
`block-raw-commands` blocks a shell segment that writes `.claude/settings.json`.
A redirect, `tee`, `cp`, `mv`, `rm`, `install`, `dd`, `sd`, or `truncate` marks a write.
A read such as `rg` or `cat` passes, so a search for a hook setting does not stop the session.
The old `pre-tool-use-guard` script is deleted.

The Stop hook runs only `.claude/hooks/stop-failure`. A text scan that reports a review candidate is gone, because each pattern it matched has an E128 analyzer owner.

`autoMode` customization belongs in user or managed settings, not project or project-local settings.
See the [Settings Reference](https://code.claude.com/docs/en/settings-reference#automode) for accepted scopes.

## Skill Workflow Contracts

Plan creation uses the plan, context, and tasks files of this repository. It names no planning-skill dependency.
See Plan in [Terminology](../terminology.md) for the file convention.

`mr-sparkle` reports reference defects but does not edit reference files during a review.
Its report carries proposed corrections for a separate approved change.
`/sparklify` runs the `mr-sparkle` review and then applies the confirmed findings in one pass.
It reuses the `/review-apply` contract and leaves `lode/` and reference files untouched.
`--fix` selects the mode, and `scripts/internal/cr-target.sh` records the flag.

Preflight phrases select `/yeet --dry-run`. Shipping retains its staleness guard and action-approval requirements.
Dead-code deletion requests approval before it deletes files outside `lode/`.
The C# verification gate still runs after namespace and naming changes.

`fix-false-positives` builds locally packed `E128.Analyzers` against client
repositories. It tests confirmed false positives in E128 and restores temporary
client changes.

[`research-analyzer-candidates`](../../.claude/skills/research-analyzer-candidates/SKILL.md)
surveys public C# and .NET blogs and articles for gaps in analyzer coverage.
The search favors .NET 11 and .NET 10 and includes .NET 9 and later releases.
.NET 9 sources inform research but do not change the supported targets.
The skill records verified gaps in the [candidate queue](../dotnet/analyzer-candidates/index.md).
It keeps normalized source URLs in the [reviewed sources ledger](../dotnet/analyzer-candidates/reviewed-sources.md).
`scripts/sweep-sources.sh` rejects duplicate and non-canonical ledger rows. The survey does not implement analyzers or code fixes.

`test-consolidation` reorganizes tests into behavior-level component integration tests.
It edits only test-related files, maps each removed test to a replacement, and keeps line and branch coverage at or above the baseline.
Merging and removal run without a separate approval prompt when a replacement exists.

## Shared Prompt and Launchers

`prompts/SystemPrompt.txt` carries the Lode method into launcher sessions.
opencode also lists it in `instructions`.
A harness that receives neither must read the file as directed by `AGENTS.md`.

The `dotnet-reference.sh` and `dotnet-reference-go.sh` launchers use the Claude CLI with their configured endpoints.
`dotnet-reference-oc.sh` uses the opencode CLI.
`dotnet-reference-codex.sh` uses the Codex CLI with the Ollama provider and
injects the shared prompt and core rules.
The launcher contracts live in the script catalog, not in session policy.

## Maintenance Checks

1. Assign each changed requirement to its owner.
2. Replace references to retired files throughout skills, scripts, and Lode documents.
3. Update `lode-map.md` when adding, moving, or removing a Lode reference.
4. Run prose and size checks on changed Lode files.
5. Inspect `/memory` and `/context all` in a fresh Claude Code session when validating actual loads.
6. Inspect opencode loads before claiming identical runtime behavior.
7. Inspect Codex hook trust and project trust before claiming identical runtime behavior.
8. Run `scripts/harness-parity.sh` (rules directory, symlink, pointers, instructions, MCP, skills, launchers), `scripts/permission-parity.sh`, and both agent mirror checks.
9. Verify script behavior with isolated fixtures before running a real external action.

Use [Instruction File Maintenance](instruction-file-maintenance.md) for evidence collection and rule retirement.

## Related

- [Codex Harness](codex-harness.md): Codex configuration, hooks, permissions, skills, and agents.
- [Shell Authoring](shell-authoring.md): prerequisites, shell lint, and script discovery.
- [Script Performance](script-performance.md): Bash contracts and verification techniques.
- [Shipping](shipping.md): branch and history safety in the shipping script.
- [Roslynk MCP](roslynk-mcp.md): repository-local tool configuration and agent wiring.
- [Podman](podman.md): container runners and smoke checks.
- [Project Structure](../dotnet/project-structure.md): SDK, package, and build configuration.
