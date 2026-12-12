# Agent Workflow Scripts
*Updated: 2026-12-12T15:08:16Z*

Three scripts remove repeated manual steps from the agent workflow. `scripts/log.sh` reads history. `scripts/test-affected.sh` selects tests. `scripts/pr-body.sh` writes the pull request body skeleton.

## Commit Log

```bash
scripts/log.sh [--n N] [--range A..B] [--path PATH] [--since DATE] [--author NAME] [--json]
```

The default prints the last 10 commits as `<short> <subject>`. `--json` prints `sha`, `short`, `date`, `author`, and `subject` for each commit. The `block-raw-git` hook names this script for a raw `git log --oneline`. The hook named `diff.sh --json` before, which reports a commit count and no list.

## Affected Test Selector

`tools/test-affected/Program.cs` holds the mapping. `scripts/test-affected.sh` runs it.

- A test file change selects the classes in that file.
- An analyzer source under `src/E128.Analyzers/` or `src/E128.Analyzers.CodeFixers/` selects the test files whose names contain the source stem.
- The match also tries the stem without the `Analyzer`, `CodeFixProvider`, `CodeFix`, or `Provider` suffix.
- A helper with no match is unmapped. The wrapper then runs the full suite.
- A project, props, targets, solution, SDK pin, or `src/E128.Reference*` change runs the full suite.
- A docs, lode, or script change selects no test.

`--strict` fails on an unmapped source file instead of falling back. `--json` prints `classes`, `unmapped`, `fallback`, and `class_count`. `--dry-run` prints the class list.

The app models each git path as a `RepoPath` record. The E128053 rule rejects a collection of path strings. A git path can name a deleted file, so `FileInfo` is wrong.

## PR Body Builder

`tools/pr-body/Program.cs` gathers the data. `scripts/pr-body.sh` forwards the flags.

```bash
scripts/pr-body.sh [--base REF] [--output PATH] [--json] [--self-test]
```

The markdown holds six sections: Executive Summary, Code Changes, Tests and Tooling, Review Guide, Rollback, and Links. Code Changes groups the changed files by area. Tests and Tooling lists the gate plan from `scripts/internal/gate-plan.sh`. The judgment sections hold an HTML comment placeholder.

`--output PATH` writes the markdown and prints the path. `--json` prints the data and the markdown.

The app runs `git` and `gate-plan.sh` through `Process.RunAndCaptureText` with a 30-second timeout. It runs no gate.

## Integration

```mermaid
flowchart LR
    A[block-raw-git] --> L[log.sh]
    B[test-affected.sh] --> T[test.sh]
    C[pr-body.sh] --> G[gate-plan.sh]
    C --> H[gh pr create --body-file]
```

`scripts/check.sh` runs both app self-tests. `scripts/internal/gate-plan.sh` adds those gates when a tool file changes. CI runs both self-tests in the lint job. The `/yeet` skill calls `pr-body.sh` before `gh pr create`.

## Invariants

- The tools do not run tests or gates. They select and render.
- The affected-test mapping is conservative. An unknown source file falls back to the full suite.
- `--strict` is the only mode that fails on a missing mapping.
- The PR body builder writes no judgment prose. The agent fills the placeholders.
- The self-tests run without repository fixtures. They use in-memory records.

## Limits

- The affected-test mapping is a name match. A test class with an unrelated name needs `--paths` or the full suite.
- The PR body builder does not run the gates and does not record test evidence. It reads the gate plan only.
- The builder reads the working tree. Run it after the last edit and before `gh pr create`.

## Related

- [Shipping](shipping.md): the ship pipeline and the gate plan.
- [Tooling Home](tooling-home.md): when a file-based app leads and when a script is enough.
- [TDD Regression Tracking](tdd-regression-tracking.md): test provenance and failure attribution.
- [Keyword Shortcuts](../../.claude/rules/keyword-shortcuts.md): the phrase triggers for these scripts.
