# Practices
*Updated: 2026-12-23T15:00:56Z*

## Design Principles

- **Immutability by default.** Prefer `record`, `readonly struct`, `init`-only properties, immutable collections (`IReadOnlyList<T>`, `FrozenSet<T>`). Mutable state requires explicit justification.
- **SOLID principles.** Single Responsibility, Open/Closed, Liskov Substitution, Interface Segregation, Dependency Inversion. Balance with YAGNI.
- **Sealed by default.** All non-abstract classes must be sealed. Enforced by custom analyzer E128005 and ArchUnitNET architecture tests (`SealedClassTests`).
- **Design trade-off priority.** When trade-offs arise: Immutability > Memory efficiency (`Span<T>`, `Memory<T>`) > CPU efficiency > Parallelism.
- **Module depth.** Give each module a small interface that hides substantial behavior. A module earns its place when deleting it would push its complexity back onto callers. Merge a module away when deletion loses nothing.
- **One owner per concept.** Put each concept in the one module that owns it. Keep special cases, ordering rules, validation, and derived values inside. Callers must not know them.
- **One obvious call shape.** Shrink the interface until there is one obvious way to call it. Drop a parameter, flag, or option when the module can derive it, every caller passes the same value, or no caller reads it. Move every caller to the new shape and delete the old path.
- **Internal compatibility.** The web app, CLI, and tests need no compatibility layer, fallback, or migration. Remove an obsolete path when you replace it.
- **Package compatibility.** Treat the published `E128.Analyzers` package surface as public. Assess consumer impact before changing that surface.
- **Simplest implementation.** Build the smallest thing that fully meets the current requirement. No speculative abstraction, no interface with one implementation, no configuration for a value that never changes, no indirection.
- **Long-term decisions.** Make an architectural decision for the long term. Never ship a stopgap for replacement later.
- **C# defaults on first write.** Use `ImmutableArray<T>` with collection expressions, and `FrozenSet`, for fixed collections. Give every enum member an explicit value. Prefer a BCL type over a hand-rolled equivalent.
- **Rob Pike's 5 Rules.** See [Rob Pike's Rules](rob-pikes-rules.md).

## Code Style Choices

- File-scoped namespaces (enforced by `.editorconfig`)
- `var` everywhere (enforced by `.editorconfig`)
- 120-character line limit
- 4-space indentation
- Allman brace style (opening brace on new line)
- `using` directives outside namespace, sorted with System first
- Implicit usings disabled: every `.cs` file has explicit `using` directives
- Primary constructors disabled (`csharp_style_prefer_primary_constructors = false`)
- Collection expressions preferred (`dotnet_style_prefer_collection_expression = true`), aligned with the E128061 code fix output
- Collection count rules live in [C# Conventions](dotnet/csharp-conventions.md).
- Source files carry no `//` or `/* */` comment. Write a public contract as an XML doc comment. Write a non-obvious constraint to [Decision Records](decisions/summary.md). `scripts/comment-scan.sh` enforces the ban.

## AI Assistant Preferences

This section holds preference detail and Chat Style. AGENTS.md owns session policy.
`.claude/rules/writing-style.md` owns artifact prose.
See [AGENTS.md](../AGENTS.md) for the always-loaded subset.

- Terse responses: code over explanation unless asked
- ISO 8601 UTC timestamps everywhere: `2026-04-09T12:00:00Z`
- No time estimates
- Ask a question only when a decision is materially ambiguous, risky, or needs
  approval. Otherwise pick the sensible default and state the choice.
- Settled decisions stay settled. Do not reopen a decision recorded in a plan,
  audit, or lode file. Bring new evidence to the maintainer instead.
- Design questions live in the `AGENTS.md` Design Thinking section.
- Every question uses the `AskUserQuestion` tool, never inline text. Give
  discrete options, never an open-ended question.
- Written artifacts follow Simplified Technical English (STE). Scope, word
  rules, sentence limits, and the self-lint checklist live in
  `.claude/rules/writing-style.md`. STE governs docs, READMEs, PR bodies,
  error messages, comments, and lode files. STE does not govern code or chat
  prose.
- Claude Code, Codex, and opencode have equal support. Never add model-specific
  content to a repo agent, skill, rule, or lode file: no model ID, no model
  alias, no `model:` field, no model-tuned guidance. Every agent and skill
  inherits the session model. Add a harness feature only when the other
  harnesses can use it or ignore it safely.
- Never use a dash as a pause in a written artifact. The ban covers the em
  dash, the en dash, the horizontal bar, the minus sign, the ASCII `--`
  stand-in, and every HTML entity form of each. Use a colon, a comma,
  parentheses, or two sentences. A `--flag` is a flag. A hyphen inside a
  range stays.
- The lode-write subset of these rules also ships in
  `prompts/SystemPrompt.txt`, together with a style self-lint. That copy
  reaches every harness: the Claude and Codex launchers inject it, and
  opencode loads it through `instructions`.
- The self-lint is `scripts/lode-check.sh`, which runs
  `.claude/skills/tech-writing/scripts/tech-writing-lint.sh` and the 250-line
  guard in one call. The lint flags the dash ban and the other mechanical
  rules. The skill file lists the judgment checks that the script cannot
  make. The rule applies to lines you write in the current turn. Never
  bulk-rewrite an untouched file to apply it.
- `scripts/prose-gate.sh` runs that lint over the always-loaded tier:
  `AGENTS.md`, `CLAUDE.md`, and `.claude/rules/*.md`. A hit fails the gate,
  so the tier stays clean without a manual review. Lazy-tier files are
  advisory. A line that names a banned form carries `prose-lint-exempt` in
  an HTML comment.

### Chat Style

Chat prose reads like a senior engineer talking to a peer in a work chat. Not
a report, a presentation, or documentation. This governs chat only. Written
artifacts stay STE per `.claude/rules/writing-style.md`.

- Plain sentences, contractions, first person. Write "this won't work <!-- prose-lint-exempt: quotes a contraction example -->
  because X", not "there is a risk that X may not achieve the desired
  outcome".
- Prefer short common words. Write "start", not "commence". Write "use",
  not "utilize".
- Active voice, direct verbs. No marketing adjectives (seamless, robust, <!-- prose-lint-exempt: quotes banned adjectives -->
  powerful). <!-- prose-lint-exempt: quotes a banned adjective -->
- Conclusion first. At most one line of why. Never walk through the
  reasoning.
- Bullets only for lists of things (files, steps, test output). Never for
  opinions.
- No hedging ("it's worth noting", "one caveat"). <!-- prose-lint-exempt: quotes a contraction example --> No meta-commentary about
  language or prompts. No "as you can see".
- Give one recommendation. Do not lay out options with trade-offs unless
  asked.

## Development Methodology

- Test-first authoring follows the execution order in `AGENTS.md` Workflow.
- Placeholder assertions and completed-test requirements live in `.claude/rules/quality-gates.md`.
- **Architecture testing** with ArchUnitNET enforces layer dependencies, naming conventions, sealed-by-default, and service patterns. See [Architecture Testing](dotnet/architecture-testing.md).

## Verification Workflow

The verification sequence lives in `.claude/rules/quality-gates.md`.
After a rename, search Lode files for the old name and update stale references.

`scripts/format.sh` runs `dotnet format`. The `--check` flag verifies formatting without edits.

## JSON Test Data and the Format Gate

`dotnet format` reports `JSON002` (probable JSON string) on a string literal that holds JSON text. It reports `JSON001` with a parse message when that literal carries a `//lang=json` marker. The analyzer ships inside the `dotnet-format` tool, so `.editorconfig` holds no setting for it.

- For valid JSON test data, put a `//lang=json` marker line above the raw string literal.
- For deliberately malformed JSON, build the text from parts, such as `"{ \"A\": " + value + " }"`.

One literal token that holds malformed JSON fails the gate on every run.

## Cross-Platform File Paths

macOS is case-insensitive. Linux CI is case-sensitive. Always use exact filesystem casing. After any rename, search for stale references.
