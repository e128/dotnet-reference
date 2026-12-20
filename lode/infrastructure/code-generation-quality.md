# Code Generation Quality with Coding Harnesses
*Updated: 2026-12-20T17:41:56Z*

Mechanisms in this repo that drive better AI code generation, ranked by impact.

## 1. Analyzers as Guardrails (highest leverage)

Deny-by-default `.globalconfig` with multiple analyzer packages means Claude writes "close enough" code and `dotnet build` immediately reports what is wrong. `TreatWarningsAsErrors=true` means nothing slips through as a warning. The AI iterates against compiler output, not instructions it might forget.

## Startup Instructions

`CLAUDE.md` imports the portable `AGENTS.md` session policy.
The core files under `.claude/rules/` load on all three supported harnesses.
Task-specific reference loads through the conditional pointers in `AGENTS.md`, not through the core glob.

## Core Contracts

- `quality-gates.md`: canonical verification, test completion, and diagnostic safety.
- `security.md`: privacy, configuration boundaries, and pooled-buffer zeroing.
- `read-before-edit.md`: file-read requirements and invalidation triggers.
- `keyword-shortcuts.md`: user phrase to script triggers. `scripts/README.md`: backend script contracts.
- `auto-approvals.md`: approval based on actions rather than wrapper paths.
- `token-efficiency.md`: result reuse and context economy.

C# idioms and time, HTTP, and async contracts live in `lode/dotnet/csharp-conventions.md`.
Test authoring and investigation live in `lode/dotnet/testing.md`.
The test execution order lives in `AGENTS.md` Workflow.

## 4. Scripts as Correct Commands

`scripts/test.sh`, `scripts/check.sh`, `scripts/build.sh`: Claude calls one script instead of figuring out the right `dotnet test --solution ... -- --filter-trait` invocation. Scripts handle MTP syntax, solution discovery, and output parsing. Eliminates "wrong command" errors.

## 5. `.editorconfig` + `dotnet format`

Format gate means the code style of Claude does not matter on first write. `dotnet format` normalizes it. The `.editorconfig` covers `var` usage, brace style, namespace style, naming conventions. No style debates.

## 6. Central Build Defaults (`Directory.Build.props` / `.targets`)

Claude does not set `TargetFramework`, `Nullable`, `OutputType`, or analyzer packages in every `.csproj`. Other projects inherit them. New projects just need the SDK and `IsTestProject=true`. Less boilerplate = fewer places for mistakes.

## 7. Skills with Step Files

The `dotnet-overhaul` skill breaks complex tasks into discrete steps with explicit agent prompts. Each step file specifies what to search for, what severity to assign, and the output format. Structured decomposition prevents Claude from trying to do everything at once.

## 8. Approval Policy and Immutability Rules

`.claude/rules/auto-approvals.md` states what runs without a prompt and what needs approval. The Design Principles bullet list in `lode/practices.md` gives concrete conversion rules rather than vague "prefer immutability." Concrete rules outperform abstract principles for code generation.

## 9. Lode as Domain Knowledge

`lode/dotnet/testing.md` describes the test-script contract. `lode/dotnet/analyzers.md` explains analyzer scoping.
Read the relevant reference before editing its subject.

## 10. Test-Specific Analyzer Overrides

`tests/.globalconfig` at `global_level=101` lets Claude write test code with underscores in names, without `ConfigureAwait`, without async suffixes, and the build still passes. Making test vs. production rules explicit prevents false failures.

## The Pattern

Make the right thing automatic and the wrong thing fail loudly:

1. Wrong code fails to build (analyzers)
2. Right commands are one script call away (scripts)
3. Style is normalized automatically (format)
4. Defaults are correct centrally (props/targets)
5. Domain knowledge has task-specific pointers in `AGENTS.md`

The repo is a **compiler-enforced style guide**: Claude iterates against errors, not instructions.

## The Review-to-Rule Loop

A review finds a defect after the code exists. The rule that prevents the
defect must reach the generating step before the next code exists. Run this
loop after every review finding.
`AGENTS.md` owns the automatic repair and analyzer approval policy.
Repair a verified defect before you start another review of that defect.
Check the candidate register and installed analyzers before you add a prevention rule.
Prefer a safe code fix. When the remedy needs policy or domain decisions, report without a fix.

1. Name the defect class. One bad line is not a class. "The fix provider read
   an ungated table" is a class.
2. Find the file that governs generation for that artifact. Analyzer code
   reads [new-analyzer-checklist.md](../dotnet/analyzers/new-analyzer-checklist.md).
   Code fix code reads [code-fix-patterns.md](../dotnet/analyzers/code-fix-patterns.md).
3. Write the rule as a pre-write decision, in the imperative. A reader must
   apply it before the first line, not after the last.
4. Keep the evidence to one sentence. Name the rule that showed the defect.
   Drop the chronology.
5. Add the test that pins the new behavior. The rule guards the next author.
   The test guards this change.

Never record a finding as a change note. A dated note tells the reader what
happened. A gate tells the reader what to do. The next session reads for the
gate.

## None of This Is Enough

Even with all these mechanisms in place, every pass will find something new. Re-running the `dotnet-overhaul` skill catches drift from new code and updated analyzers. Periodic code reviews surface design issues that no analyzer can detect. Running a second review with a different model finds blind spots the first model normalized over. Updating analyzer packages introduces new rules that flag previously-clean code.

This is not a failure state. It is the intended workflow. The goal is not zero findings. The goal is a **narrowing cone of quality**: each pass raises the floor, tightens the constraints, and leaves fewer places for defects to hide. The first overhaul run on a legacy codebase produces many findings. The second run finds fewer. The periodic maintenance run finds few. The cone narrows but never closes, and that is fine.

## Related

- [Claude Code Maintenance](claude-code-maintenance.md)
- [Analyzers](../dotnet/analyzers.md)
- [Testing](../dotnet/testing.md)
- [Practices](../practices.md)
