# Harness Maintenance
*Updated: 2027-01-01T19:53:51Z*

## Primary Harness

opencode is the primary harness. The portable instruction set is `AGENTS.md` and `rules/`.
Claude Code and Codex remain supported through compatibility shims and mirrors.
Do not create a `CLAUDE.md`.

## Instruction Loads

`AGENTS.md` owns portable session policy and task-reference pointers.
opencode loads it natively, lists `prompts/SystemPrompt.txt` and `rules/*.md` in
`opencode.json`, and receives both through its `instructions` glob.
Codex loads `AGENTS.md` natively and receives the shared prompt and rules from
its launcher or SessionStart hook. See [Codex Harness](codex-harness.md).
Claude Code reads `AGENTS.md` directly because no `CLAUDE.md` exists.
The `.claude/rules` relative symlink to `../rules` keeps Claude Code discovery.

The core rule directory holds policy needed before an action: routing, approval,
verification, privacy, and writing constraints.
Task-specific reference lives outside that directory. Read it when the condition
in `AGENTS.md` applies.
`AGENTS.md` links every rule file.
`scripts/harness-parity.sh` checks the layout, the symlinks, and the pointers.

Claude Code supports `paths` frontmatter for path-scoped rules. Do not assume
opencode applies that frontmatter when loading its instruction glob.
This repository keeps its rules always loaded on all three harnesses.

## Rule Ownership

Each requirement has one owner. Entry points link to the owner instead of copying its contract.

- `AGENTS.md`: session startup, task pointers, test execution order, TDD tracking commands, supported targets, design questions, and git workflow.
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
The review-to-rule method lives in [Code Generation Quality](code-generation-quality.md).
The Codebase Gardening section owns the recurring weed sweep.
The deep pass over the eight hardening areas belongs to the `hardening-auditor`
agent in `agents/hardening-auditor.md`.

- `lode/practices.md`: design principles, module ownership, interface depth, and chat style.
- `lode/dotnet/csharp-conventions.md`: C# idioms, time and HTTP contracts, async rules, and reuse searches.
- `lode/dotnet/testing.md`: test authoring, runner configuration, SDK checks, and test investigations.
- `lode/dotnet/analyzers/authoring.md`: registration, analysis APIs, generated code, code fixes, and test snippets.
- `lode/dotnet/analyzers/summary.md`: analyzer architecture.
- `lode/dotnet/analyzer-candidates/index.md`, `catalog.md`, and `skipped-decisions.md`: candidate queue, shipped rules, and skipped shapes.
- `lode/infrastructure/shell-authoring.md`: tool prerequisites and shell-authoring verification.
- `lode/infrastructure/tooling-home.md`: the automation tier order, the native AOT publish rule, and the ban on Rust and Go tooling.
- `lode/infrastructure/shipping.md`: shipping-script branch guards, verification order, and unpushed-commit handling.
- `lode/infrastructure/tdd-regression-tracking.md` and `tdd-regression-commands.md`: regression tracking and failure attribution.
- `lode/infrastructure/harness-maintenance.md`: instruction and harness changes.

## Harness-Specific Assets

opencode assets are `opencode.json`, `.opencode/skills/`, `.opencode/hooks/`,
`.opencode/plugins/`, `.opencode/agents/`, `.opencode/agent-assets/`, and `.opencode/tmp/`.
The `.opencode/agents/` and `.opencode/agent-assets/` trees are generated.
The shared hooks and skills are canonical and serve every harness.
The `agents/` directory is the agent source of truth.

Claude Code assets are `.mcp.json`, `.claude/settings.json`, `.claude/statusline.sh`,
and the compatibility symlinks `.claude/rules`, `.claude/skills`, and `.claude/agents`.

Codex assets are `.codex/config.toml`, `.codex/hooks.json`, `.codex/rules/`,
the generated `.codex/agents/` tree, and the `.agents/skills` link.
See [Codex Harness](codex-harness.md).

Portable assets are `AGENTS.md`, `rules/`, `agents/`, scripts, Lode references,
and the shared prompt. They use ordinary markdown or Bash contracts.
Do not move a portable rule into a harness-only asset.
Skills live in `.opencode/skills/`. opencode reads that directory natively,
Claude Code and Codex read it through symlinks.

## Agent Definitions

`agents/` holds the agent source files with Claude-compatible frontmatter.
`scripts/internal/opencode-agents.sh sync` generates `.opencode/agents/` and
`.opencode/agent-assets/`. `scripts/internal/codex-agents.sh sync` generates
`.codex/agents/` as TOML files. `/yeet` runs both syncs.
Never hand-edit either generated tree.

opencode discovers its agent directory recursively. Keep non-agent assets in the
generated asset tree, not inside `agents/`.
The opencode mirror translates the source permissions into the ordered
`permissions` array. Codex custom agents hold `name`, `description`, and
`developer_instructions`. They inherit the parent permissions and tool set.
Definitions inherit the session model rather than pinning a model or version.

## Enforcement

Instruction text supplies context. Hooks and script guards enforce operations.
`.opencode/hooks/block-raw-git`, `block-raw-commands`, `block-denied`, and
`block-sleep-poll` enforce the routing contract.
`block-sleep-poll` denies sleep polling and names the wait replacement.
See [wait-loop.md](wait-loop.md).
All harnesses source `.opencode/hooks/hook-segments.sh` and fail closed on a malformed payload.
The opencode guardrail plugin invokes the same hook scripts.
The Codex hooks file invokes the same hook scripts through its adapters.
`scripts/hook-test.sh` drives every hook, including every known bypass.
It also checks that every hook the guardrail plugin and the Codex hooks file name exists.
A wrapper path does not authorize a push, history rewrite, or protected deletion.

`.opencode/hooks/post-edit-check` runs after an `Edit`, `MultiEdit`, or `Write`
call. It checks the edited file only: a non-doc comment above the baseline in
`src/`, the 250-line limit and the timestamp line in `lode/`, and the style
lint on the instruction tier. A hit returns as additional context and never
blocks. Codex runs it through `.codex/hooks/post-tool-use`, and opencode
through the guardrail plugin.

`validate-agent-frontmatter --strict --all` checks every file under `agents/`
and `.opencode/skills/`: the required fields, a skill name that matches its
directory, no `model:` pin, and no `effort:` field outside the allow list. It
exits 1 on a finding. The hook mode on a commit only warns.

`.opencode/hooks/post-format-reread-reminder` fires only when the command runs a
format, check, CI, or ship script. A script filename passed as a search argument
does not fire it, so a repository search stays quiet.

opencode evaluates permissions in order and uses the last match. Its policies
can tighten that result. `opencode.json` is the primary permission configuration.
Claude Code mirrors the deny and ask tiers in `.claude/settings.json` and
evaluates deny, ask, then allow. Codex uses a permissions profile, a
`block-denied` hook for the deny list, `ask.rules` for the shell ask tier, and
`block-settings-edit` for the permission-file gate.
The approval owner is `rules/auto-approvals.md`.
`scripts/permission-parity.sh` compares all three harnesses.
`scripts/harness-parity.sh` compares the instruction, MCP, skill, and launcher setup.
See [opencode Guardrails](opencode-guardrails.md) for tool interception and the
hook contract.

## Permission Gates

`opencode.json` asks for approval before an edit to itself, a guardrail hook
under `.opencode/hooks/` or `.codex/hooks/`, or `.claude/settings.json`.
Claude Code mirrors those ask rules in `.claude/settings.json`.
`block-settings-edit` carries the same barrier to Codex.
`block-raw-commands` blocks a shell segment that writes a permission file.
A redirect, `tee`, `cp`, `mv`, `rm`, `install`, `dd`, `sd`, or `truncate` marks a write.
A read such as `rg` or `cat` passes, so a search for a setting does not stop the session.

`block-denied` reads the deny list from `opencode.json`.
Codex runs that hook on every shell call, so all harnesses share one deny list.

The Stop hook runs only `.opencode/hooks/stop-failure`. A text scan that reports
a review candidate is gone, because each pattern it matches has an E128 analyzer owner.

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

[`research-analyzer-candidates`](../../.opencode/skills/research-analyzer-candidates/SKILL.md)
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

`scripts/dotnet-reference-oc.sh` is the opencode launcher.
Before launch it checks every `opencode.json` `instructions` entry resolves and
exits 1 when the charter or the `rules/*.md` glob is missing, because opencode
skips a missing instruction entry silently.
`scripts/dotnet-reference.sh` and `dotnet-reference-go.sh` use the Claude CLI with their configured endpoints.
`scripts/dotnet-reference-codex.sh` uses the Codex CLI with the Ollama provider and
injects the shared prompt and core rules.
The launcher contracts live in the script catalog, not in session policy.

## Maintenance Checks

1. Assign each changed requirement to its owner.
2. Replace references to retired files throughout skills, scripts, and Lode documents.
3. Update `lode-map.md` when adding, moving, or removing a Lode reference.
4. Run prose and size checks on changed Lode files.
5. Inspect opencode loads before claiming runtime behavior.
6. Inspect Codex hook trust and project trust before claiming identical runtime behavior.
7. Inspect Claude Code memory loads when validating Claude compatibility.
8. Run `scripts/harness-parity.sh`, `scripts/permission-parity.sh`, and both agent mirror checks.
9. Verify script behavior with isolated fixtures before running a real external action.

Use [Instruction File Maintenance](instruction-file-maintenance.md) for evidence collection and rule retirement.

## Related

- [Codex Harness](codex-harness.md): Codex configuration, hooks, permissions, skills, and agents.
- [opencode Guardrails](opencode-guardrails.md): plugin mapping and permission hooks.
- [Shell Authoring](shell-authoring.md): prerequisites, shell lint, and script discovery.
- [Script Performance](script-performance.md): Bash contracts and verification techniques.
- [Shipping](shipping.md): branch and history safety in the shipping script.
- [Roslynk MCP](roslynk-mcp.md): repository-local tool configuration and agent wiring.
- [Podman](podman.md): container runners and smoke checks.
- [Project Structure](../dotnet/project-structure.md): SDK, package, and build configuration.
