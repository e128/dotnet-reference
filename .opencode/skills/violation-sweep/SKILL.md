---
name: violation-sweep
description: >
  Scans source, .opencode/, and agents/ files for anti-pattern violations, applies the top
  mechanical fixes, and reports pre/post counts.
when_to_use: >
  violation sweep, sweep violations, fix violations, clean violations,
  sweep all violations, fix anti-patterns, sweep skills.
allowed-tools: Bash, Read, Edit, AskUserQuestion
argument-hint: "[--dry] [--claude]"
---

# Violation Sweep

Scan for anti-pattern violations, apply mechanical fixes, and report counts.
Each pattern has an E128 analyzer owner, so the build is the scan. The old
`violation-scan.sh` script is deleted.

## Steps

### 1. Pre-fix scan

```bash
scripts/build.sh --warnings
```

Count the diagnostics per rule ID in the table below. With `--claude`, also
read `.opencode/skills` and `agents` for code samples that break the
same patterns. If no owned diagnostic remains, emit "No violations found." and
stop: skip Steps 2-4.

### 2. Fix top mechanical categories (or --dry preview)

For the top 3 rule IDs by count, apply the fix. These are mechanical
substitutions. Prefer the rule's code fix through Roslynk (`apply_code_fix`)
when one exists:

| Rule    | Pattern         | Fix                                                                 |
| ------- | --------------- | ------------------------------------------------------------------- |
| E128003 | datetime-now    | Inject `TimeProvider` via DI. Use `timeProvider.GetUtcNow()`        |
| E128004 | new-httpclient  | Inject `IHttpClientFactory`. Use `factory.CreateClient()`           |
| E128007 | async-void      | Change return type to `async Task` (except event handlers)          |
| E128008 | sync-over-async | `await` the task instead of `.Result` / `.GetAwaiter().GetResult()` |

For each reported file: Read it, apply the fix with Edit.

**If `--dry` was passed:** report the files and intended fix per pattern, then
stop: skip Steps 3 and 4.

### 3. Post-fix scan (normal mode only)

Re-run the same scan command from Step 1 and capture the post-fix total.

### 4. Show the diff, then stage on confirmation (normal mode only)

Present the changed files before staging:

```bash
scripts/diff.sh --json
```

After the user confirms, stage:

```bash
scripts/internal/stage.sh --include-new
```

### 5. Report

Emit a summary table:

```
Violation Sweep

  Pre-fix total:    N violations
  Post-fix total:   N violations  (or: N/A — dry run)
  Categories fixed: pattern-name (N→M), pattern-name (N→M), ...
  Deferred:         pattern-name (needs human review), ...
```

## Rules

- **Stage only: do not commit**, caller handles the commit
- **Skip context-sensitive fixes**: event-handler `async void`, intentional
  `DateTime.Now` in tests, etc. Surface these in the "Deferred" row.
- **`--dry` skips writes and staging**: scan + preview only
- **Top 3 only**: cap fixes at 3 pattern categories per sweep to keep scope bounded
- **Re-Read before Edit after any format run**: a format pass invalidates prior reads
