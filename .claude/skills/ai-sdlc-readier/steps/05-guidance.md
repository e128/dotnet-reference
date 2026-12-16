# Integrated Guidance

Run this after Architecture Tests. Use [guidance.md](../guidance.md) as the source for
design, state-machine, module-design, reuse, dangerous-operation, reference-cleanup,
analyzer-fix, and pull request evidence guidance. Integrate missing requirements into the
active instruction file. Do not create a separate guidance file in the target and do not
add an import for one. Do not edit agent harness configuration other than the instruction
file this step names.

1. **Choose the active instruction file.** Inspect root `CLAUDE.md`, `.claude/CLAUDE.md`,
   `CLAUDE.local.md`, `AGENTS.md`, and their imports before choosing an owner. Reuse root
   `CLAUDE.md`, otherwise `.claude/CLAUDE.md`. When the chosen file imports `AGENTS.md`,
   integrate portable guidance there instead. Preserve local overrides and check them for
   equivalent or conflicting guidance. Do not copy them into tracked files. When only
   `AGENTS.md` exists, integrate there and create root `CLAUDE.md` with `@AGENTS.md`.
   Otherwise create root `CLAUDE.md` for missing guidance.
2. **Read existing instructions and source guidance.** Follow local file references when
   instructions delegate ownership of a requirement. Count a requirement as covered only
   when the referenced file states equivalent guidance. When a reference cannot be read,
   report the requirement as unverified and do not duplicate its content. Equivalent
   wording satisfies a requirement even when it differs from the source template.
3. **Integrate only missing requirements into existing sections.** Place design and module
   guidance with existing design guidance. Place reuse guidance with existing coding or
   workflow guidance. Place the gate-weakening rule and the analyzer-fix guidance with
   existing quality or safety guidance. Place instruction-placement rules with existing
   workflow or coding guidance. Place behavior-verification rules with existing testing
   guidance. Place reference-cleanup requirements with existing
   dependency or build guidance. Place pull request evidence requirements with existing
   review or writing guidance. Adapt project paths and commands to the recorded contract.
   Do not copy example project names. These instructions govern later descriptions, not
   setup completion or hosted policies. Keep existing test-pattern guidance unchanged. Add
   a section only when no suitable section exists. Preserve source wording for new
   guidance, except omit the generic "Exercise abstract thinking" exhortation. Keep
   unrelated instructions, formatting, line endings, and ordering unchanged.
4. **Previous skill output.** A prior run of this skill could have written a guidance copy
   in the target. Do not create or import one. When an existing copy exactly matches the
   source template, back it up in the working results folder. Before removal, verify that
   permanent instruction sources cover its requirements. Remove only that copy and its
   exact standalone imports. When the file is absent, remove exact stale imports. Preserve
   differing copies and legacy markers and report them for review. Do not infer ownership
   from a filename alone.
5. **Check import syntax.** Claude Code resolves `@path` imports, not `@import path`.
   Report each `@import` line, and each import whose target is missing, as a finding. An
   `@import` line loads nothing.
6. Record the active instruction file, requirements already covered, additions, import
   findings, and any preserved stale file or import under `guidance` in the manifest.
