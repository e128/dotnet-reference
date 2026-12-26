# Decision Records

*Updated: 2026-12-26T18:35:04Z*

Source files in `src/` carry no line comments. `scripts/comment-scan.sh` enforces that rule. The ban covers a comment at the start of a line and a trailing comment after code. A `//` inside a string or character literal stays allowed, because it is data. A fact that cannot be read from the code belongs here, not in a comment.

Each page groups the decisions of one area. A `##` heading names the type that carried the original comment. A bullet names one constraint and the reason it holds.

## Pages

- [analyzer-reliability.md](analyzer-reliability.md): Reliability rule detection limits and Roslyn behavior.
- [analyzer-reliability-batch-2.md](analyzer-reliability-batch-2.md): 2026-12-06 reliability rule decisions.
- [analyzer-cross-tree.md](analyzer-cross-tree.md): Cross-tree declaration reads, E128269, and the E128033 report location fallback.
- [analyzer-security.md](analyzer-security.md): Security, unsafe, and file-system rule decisions.
- [analyzer-performance.md](analyzer-performance.md): Performance rule gates and rewrite safety.
- [analyzer-testing.md](analyzer-testing.md): Test-code rule heuristics.
- [analyzer-design.md](analyzer-design.md): Design and maintainability rule shapes.
- [analyzer-style.md](analyzer-style.md): Style rule decisions.
- [analyzer-package-adoption.md](analyzer-package-adoption.md): Eight adopted third-party packages and the local E128 analyzer projects, with licenses and dispositions.
- [analyzer-package-ports.md](analyzer-package-ports.md): Rules ported from third-party packages, including the 26 VSTHRD ports and the decision to keep the threading package, with source licenses and divergences.
- [analyzer-helpers.md](analyzer-helpers.md): Shared analyzer helpers and union types.
- [analyzer-severity.md](analyzer-severity.md): The rules that default to Error, and the reason for each.
- [code-fixers-design.md](code-fixers-design.md): Design code fix providers.
- [code-fixers-reliability.md](code-fixers-reliability.md): Reliability code fix providers.
- [code-fixers-performance.md](code-fixers-performance.md): Performance code fix providers.
- [code-fixers-style.md](code-fixers-style.md): Style code fix providers.
- [code-fixers-security.md](code-fixers-security.md): Security code fix providers and declined security fixes.
- [code-fixers-other.md](code-fixers-other.md): Testing, unsafe, and file-system fixes.
- [code-fixers-helpers.md](code-fixers-helpers.md): Shared fixer syntax helpers.
- [reference.md](reference.md): Reference CLI, core, and web app decisions.
- [licensing.md](licensing.md): Split license scope for analyzer projects and package under MIT, rest under MITNC-1.0.

## Add a Decision

1. Confirm the constraint against the code.
2. Add a bullet under the type heading, or add a heading for a new type.
3. State the constraint and the reason. Keep the sentence under 25 words.
4. Run `scripts/lode-check.sh <file>`.

`scripts/comment-scan.sh` enforces the ban and runs inside `scripts/check.sh`. The `/delete-comment` skill repeats the migration on another tree. Analyzer authoring rules live in [Analyzer Authoring](../dotnet/analyzers/authoring.md).
