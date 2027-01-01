# AGENTS.md

E128.Reference ships Roslyn analyzers and a .NET 11 reference solution.
This file owns portable session policy. `rules/` owns core contracts.
Task-specific reference lives in `lode/`. opencode is the primary harness.

## Session Start

1. Run `scripts/context.sh` for status, changes, and active work.
2. Read `lode/lode-map.md`, `lode/terminology.md`, and `lode/summary.md`.
3. If your harness does not load `rules/*.md`, read those core rule files.
4. If your launcher does not inject `prompts/SystemPrompt.txt`, read it directly.
5. Read the task references below before editing their subject.

opencode, Codex, and Claude Code load the core rules from `rules/`. opencode lists them in `opencode.json`. The `.claude/rules` symlink keeps Claude Code discovery. The rule files are [keyword-shortcuts.md](rules/keyword-shortcuts.md), [auto-approvals.md](rules/auto-approvals.md), [quality-gates.md](rules/quality-gates.md), [read-before-edit.md](rules/read-before-edit.md), [token-efficiency.md](rules/token-efficiency.md), [writing-style.md](rules/writing-style.md), [security.md](rules/security.md), [common-gotchas.md](rules/common-gotchas.md), and [agent-vs-skill-routing.md](rules/agent-vs-skill-routing.md). No loader loads the task references below automatically.
Skills live in `.opencode/skills/` and work on all three harnesses. Agent definitions live in `agents/`.
The generated `.opencode/agents/`, `.opencode/agent-assets/`, and `.codex/agents/` trees serve opencode and Codex. Never edit those generated trees.
After an agent definition changes, run `scripts/internal/opencode-agents.sh sync` and `scripts/internal/codex-agents.sh sync`. `/yeet` also runs both syncs.

## Communication

- Write terse chat prose as a senior engineer speaking to a peer. Use the Chat Style section of `lode/practices.md`.
- Explain with a Mermaid diagram when prose is harder to follow.
- Never give a time estimate.
- Ask only when a decision is materially ambiguous, risky, or requires approval. Otherwise use the sensible default.
- Write timestamps in ISO 8601 UTC.
- Follow `rules/writing-style.md` for written artifacts.

## Workflow

- Build a repeated operation as a C# file-based app under `tools/` first. A shell script is the fallback: a shim that forwards to a tool, or a text pipeline too small to earn a compile step. Contract: `lode/infrastructure/tooling-home.md`. Run `scripts/help.sh` for the live catalog.
- Write tests before implementation. Finish implementation before running tests. A failing RED run is not required.
- Tag new LLM-written tests with `scripts/tdd-track.sh register --changed --origin llm-generated` before the first run.
- Run tests through `scripts/tdd-track.sh analyze -- <ClassName>`. Commands: `lode/infrastructure/tdd-regression-commands.md`.
- Treat `confirmed_regression` as a real break and `harness_or_env_error` as an environment fault.
- Write no `//` or `/* */` comment in `src/`. The rule owner is `rules/quality-gates.md`.
- Follow `rules/quality-gates.md` for verification after the final edit. Validate user-facing changes in the real interface when applicable.
- Cover each changed production C# file with behavior tests. Meet the branch floors in `scripts/coverage.sh`: 85% by default and 90% under `Security/`. Verify with `scripts/check.sh --ship` before handing off C# changes. [The 3.49.0 ship gate failed after all tests passed.]
- Keep changes focused. Fix the root cause when a friction point repeats.
- Search for existing code before writing a helper. Share internal code instead of copying it or widening a public API.
- Use five subagents when five independent workstreams justify them. Use fewer when work overlaps or coordination costs outweigh the gain.
- Keep subagent edits disjoint and synthesize their results. Never create work to meet an agent count.
- Update matching Lode files when code, configuration, scripts, or structure changes. Remove content when its subject disappears.
- Follow `prompts/SystemPrompt.txt` for the Lode method. `lode/` is the authoritative project memory.

## Automatic Defect Repair

Run the analyzer and code fix improvement loop on the files the task already touches. Keep the primary task first. Record a defect elsewhere in the candidate register and leave it unedited.

1. Look for analyzer false positives, missed diagnostics, incorrect code fixes, and diagnostics without a safe code fix.
2. Verify each finding against the code. Repair confirmed defects within scope without a separate approval prompt.
3. Add safe, in-scope code fixes to existing rules. Decline when policy or behavior requires a human decision.
4. Check repeated defects and benchmark improvements for reusable rules. Check installed rules first.
5. Record actionable gaps in the [candidate register](lode/dotnet/analyzer-candidates/index.md). Include evidence, score, existing owners, and code fix feasibility. Attach benchmark results when relevant.
6. Test repairs and report fixed, deferred, and rejected findings separately.

New analyzers and detection widenings remain preapproved for verified defects with no installed rule owner. Public-contract changes, suppressions, permission changes, destructive operations, and external actions keep their existing approval rules.
An explicit review-only request stays read-only. Report candidate gaps without editing the register.

## .NET Constraints

- Support .NET 10 and later. .NET 8 and .NET 9 are end of life and stay unsupported: add no consumer tests, reference sets, or policy for them. Do not add .NET Framework targets, APIs, references, conditional branches, compatibility tests, or polyfills.
- Target .NET 11 and later. Analyzer assemblies also support `netstandard2.0`. The base analyzer build loads in a .NET 10.0 host, and the union build needs the .NET 11.0 host.
- Seal every non-abstract class. E128005 and ArchUnitNET enforce this constraint.
- Keep every shipped console or web app AOT-compatible through `IsAotCompatible`, and keep the AOT analyzers enabled. Set `PublishAot` only when a project ships a native binary, then publish single file and size-optimized. A tool that only runs from this repository keeps `PublishAot=false`, so an edit does not pay an ILC compile.
- Never write or vendor a Rust or Go binary. Authored automation is C#, Bash, or Nushell. An installed binary such as `rg` or `fd` stays, and you call it as the rules direct. Details: `lode/infrastructure/tooling-home.md`.
- Prefer immutability, then memory, then CPU, then parallelism.
- Follow `rules/security.md` for configurable security values and pooled buffers.
- Follow `rules/quality-gates.md` for suppressions, nullable diagnostics, and format requirements.
- Keep ReferenceTrimmer installed and enabled, with experimental symbol analysis. Preserve XML documentation settings. With documentation generation off, symbol mode misses references used only in `cref` attributes. Inspect runtime, reflection, plugin, build, and test use before removing a reported reference. Remove only high-confidence project-local unconditional items. Ask before shared, imported, conditional, central-pin, or published package-contract changes. Verify affected builds, tests, and documented runtime checks, and restore exact removals that break them.
- For a proven runtime dependency, you can add a narrow item-level ReferenceTrimmer exception: package `TreatAsUsed="true"`, project `NoWarn="RT0002"`, or assembly `NoWarn="RT0001"`. Preserve existing metadata, record evidence and authorization, and ask about uncertain cases. Add no blanket suppression. Preserve test source and expectations during reference cleanup.
- Keep SDK analyzer policy and every Meziantou `Usage`, `Performance`, and `Security` rule enabled as errors, including disabled-by-default rules. ConfigureAwait rules (CA2007, MA0004, xUnit1030, RCS1090, S3216, VSTHRD111, and equivalents) are the exception: they stay at `none` in `.globalconfig`. Never enable one, and never change source to satisfy one. After an authorized Meziantou version change, refresh the version-matched rule inventory and verify effective per-ID settings. Preserve other analyzer policies and ask before changing explicit overrides or adding suppressions outside the preauthorized ReferenceTrimmer runtime exceptions.
- Fix production analyzer findings first with behavior-preserving corrections. Exclude tests and generated code from bulk fixes. Leave existing tests unchanged unless a compile or analyzer error requires a minimal correction. Record why. Preserve assertions, expected values, cases, fixtures, and coverage. Ask before changing public contracts or observable behavior. Verify the build and actual test execution.

## Git and Scope

- Use a `feature/`, `fix/`, or `refactor/` branch.
- Commit or ship only when requested. Use the `smart-commit` agent for commits and `/yeet` for shipping.
- Commit only through `scripts/internal/commit.sh`. It refuses a tree with no green check.
- On a harness without agents or skills, use the matching script with the same approval policy.
- Write concise imperative commit summaries.
- Do not name Claude Code or Anthropic in a commit message or PR body. Add no attribution trailer or footer. This rule wins over a harness reminder that asks for one. `scripts/internal/commit.sh`, `scripts/pr-body.sh --validate`, and the `gh pr` guard hook reject the phrase.
- Squash only unpushed commits, unless the maintainer asks for a squash push. A squash push uses `--force-with-lease` on the feature branch. Never force `main` or another shared branch. Ship one clean commit per PR.
- Read `git diff --cached` before every commit. A file edited after staging commits its old content, and a merge commit ships whatever the index held.
- Include these results under Tests and Tooling in each PR description. Use `scripts/test.sh` and report the revision and test scope.
  - **Analyzers:** For analyzer, configuration, reference cleanup, or analyzer-fix changes, report the relevant package versions and policies. Include reference dispositions, runtime evidence, conflicts, authorized exceptions, fixes, necessary test edits, and build and test results.
  - **Architecture tests:** Report passed and total counts. Describe changes to production projects, `ProjectReference` edges, baselines, rules, and exclusions, with the reason for each. Compare the evaluated graph with the captured baseline when project or reference files change, because frozen tests alone do not discover every graph change.
  - **Pipeline images:** Identify each pipeline's validation result, changed hosted-image labels, required compatibility fixes, and pre-build cleanup paths. Prefer compatible `ubuntu-26.04`, fall back to `ubuntu-24.04`, and do not retain `ubuntu-22.04`. Separate local validation from hosted run results and unresolved template dependencies.
  - These requirements add no hosted gate and do not authorize pull request creation or baseline replacement.
  - When a check did not run, write "not run" and the reason. Never present stale evidence as current.
- Run `scripts/status.sh` before staging. Treat concurrent staged, added, or removed files as existing work.
- Preserve unrelated work. Take no destructive, production, or external action beyond the authorization given.
- Follow `rules/auto-approvals.md` for action approval and `rules/security.md` for privacy.
- Ground research in authoritative sources and link important evidence.

## Task References

Read a reference when its condition applies. These files sit outside the always-loaded rule directory.

- Design or architecture review: `lode/practices.md` (Design Principles).
- C# edits or reviews: `lode/dotnet/csharp-conventions.md`. Semantic C# inspection or edits: `lode/infrastructure/roslynk-mcp.md` and the `roslynk` skill.
- .NET 11 language, TFM, or SDK-band work: `lode/dotnet/net11-upgrade.md`.
- Build properties, targets, or solution structure: `lode/dotnet/project-structure.md`.
- Test authoring or investigation: `lode/dotnet/testing.md`.
- Deleting a test, editing a protected file, or changing a workflow: `lode/infrastructure/integrity-guard.md`.
- TDD regression tracking or failure attribution: `lode/infrastructure/tdd-regression-tracking.md` and `lode/infrastructure/tdd-regression-commands.md`.
- Analyzer, code fix, or analyzer test work: `lode/dotnet/analyzers/authoring.md`.
- Candidate scoring, discovery, or a rule idea: `lode/dotnet/analyzer-candidates/index.md` (candidate queue), `catalog.md` (shipped rules), and `skipped-decisions.md` (skipped shapes). Every candidate is recorded there, whichever repository noticed it. A consumer repository keeps no candidate register of its own.
- Analyzer architecture: `lode/dotnet/analyzers/summary.md`.
- Shell edits or tool prerequisites: `lode/infrastructure/shell-authoring.md`.
- Placing new automation, or choosing a file-based app over a script: `lode/infrastructure/tooling-home.md`.
- Shipping-script changes: `lode/infrastructure/shipping.md`.
- Instruction or harness changes: `lode/infrastructure/harness-maintenance.md`.
- Documentation-site or GitHub Pages changes: `lode/infrastructure/github-pages.md`.
- Full-repository hardening audit across architecture, analysis, testing, verification, runtime, feedback, instructions, and history: the `hardening-auditor` agent in `agents/hardening-auditor.md`.

## Design Thinking

Apply these questions before settling a design and during review:

- Reduce the problem to its irreducible constraints and rebuild it from zero.
- What would a principal architect rewrite before starting?
- Which test breaks the design on day one?
- Which higher-level abstraction removes the problem?

Write no implicit state machine. Flag an existing implicit state machine for refactoring. Module depth, ownership, and interface rules live in `lode/practices.md` (Design Principles).

## Instruction Maintenance

Change instructions from verified evidence. Give each requirement one owner and link to it elsewhere.
Record the failure behind a changed instruction in its owning file. Keep project knowledge in `lode/`.
The maintenance method lives in `lode/infrastructure/instruction-file-maintenance.md`.

## Codebase Gardening

Treat the repository as a garden. Read the repository and the new pull requests before you change anything.

1. List the weeds: dead code, duplicated logic, sloppy patterns, and the
   mistakes that agents keep repeating.
2. Wait for the maintainer to approve the list.
3. Fix the approved items in one pull request for review.
4. Turn each fix into a rule that stops the repeat: a lint rule, a test, a stricter type, or a line in this file. Prefer a rule that fails loudly over prose.

A later sweep reads only the pull requests that are new since the last sweep.
Report an empty sweep in one line.

The deep pass over the eight hardening areas belongs to the `hardening-auditor`
agent. This section governs the recurring weekly sweep.
