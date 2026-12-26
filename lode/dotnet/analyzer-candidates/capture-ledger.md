# Analyzer Candidates: Capture Ledger
*Updated: 2026-12-26T04:49:40Z*

A capture records a correction before anyone scores it. The same shape counts
up, and the third capture opens a roadmap item. A C# capture lands here. A
Nushell or Markdown capture stays in the consumer repository ledger.
The open register lives in [index.md](index.md).

### Captured: Anchor the read sentinel root to the project root, not the process working directory (1/3): score pending
> **Key**: `anchor-the-read-sentinel-root-to-the-project-root-not-the-pro`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Anchor the read sentinel root to the project root, not the process working directory
> **Why**: Hooks read the sentinel from the project root, so a relative root writes to the caller's subtree and leaves the read marker missing
> **Source**: `review 2026-12-23T23:58:57Z`, occurrence 1 of 3

### Captured: Filter --not matches out of context lines as well as match lines (1/3): score pending
> **Key**: `filter-not-matches-out-of-context-lines-as-well-as-match-line`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Filter --not matches out of context lines as well as match lines
> **Why**: An excluded line can still leak through context_before or context_after in text and JSON output
> **Source**: `review 2026-12-23T23:59:01Z`, occurrence 1 of 3

### Captured: Honor output mode flags in JSON output or reject the combination (1/3): score pending
> **Key**: `honor-output-mode-flags-in-json-output-or-reject-the-combinat`
> **Class**: `design`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Honor output mode flags in JSON output or reject the combination
> **Why**: A mode flag that JSON silently ignores makes callers parse the wrong shape
> **Source**: `review 2026-12-23T23:59:01Z`, occurrence 1 of 3

### Captured: Count file lines only when the report mode, sort, or JSON shape needs them (1/3): score pending
> **Key**: `count-file-lines-only-when-the-report-mode-sort-or-json-shape`
> **Class**: `perf`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Count file lines only when the report mode, sort, or JSON shape needs them
> **Why**: Eager line counting streams every matched file for count and list modes and fails on unreadable files
> **Source**: `review 2026-12-23T23:59:01Z`, occurrence 1 of 3

### Captured: Treat a dotfile name as having no extension (1/3): score pending
> **Key**: `treat-a-dotfile-name-as-having-no-extension`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Treat a dotfile name as having no extension
> **Why**: Path.GetExtension returns the whole dotfile name and reports it as an extension group
> **Source**: `review 2026-12-23T23:59:01Z`, occurrence 1 of 3

### Captured: Map regex match timeouts to an exit-2 diagnostic at the command boundary (1/3): score pending
> **Key**: `map-regex-match-timeouts-to-an-exit-2-diagnostic-at-the-comma`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Map regex match timeouts to an exit-2 diagnostic at the command boundary
> **Why**: TimeoutException escapes Runner and exits with a stack trace instead of the CLI error contract
> **Source**: `review 2026-12-23T23:59:01Z`, occurrence 1 of 3

### Captured: Convert ripgrep byte offsets to character indices before reporting a column (1/3): score pending
> **Key**: `convert-ripgrep-byte-offsets-to-character-indices-before-repo`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Convert ripgrep byte offsets to character indices before reporting a column
> **Why**: UTF-8 multibyte characters shift the reported JSON column past the visual position
> **Source**: `review 2026-12-23T23:59:01Z`, occurrence 1 of 3

### Captured: Allow colon characters in explicit path-mode arguments (1/3): score pending
> **Key**: `allow-colon-characters-in-explicit-path-mode-arguments`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Allow colon characters in explicit path-mode arguments
> **Why**: A path with a colon is rejected as a range spec even when the caller selected --lines, --head, or --tail
> **Source**: `review 2026-12-23T23:59:01Z`, occurrence 1 of 3

### Captured: Strip the ArgumentException parameter suffix before printing CLI diagnostics (1/3): score pending
> **Key**: `strip-the-argumentexception-parameter-suffix-before-printing-`
> **Class**: `style`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Strip the ArgumentException parameter suffix before printing CLI diagnostics
> **Why**: Users should not see internal C# parameter names in tool errors
> **Source**: `review 2026-12-24T00:26:51Z`, occurrence 1 of 3

### Captured: Route external command argument assembly and replacement grammar through one adapter (1/3): score pending
> **Key**: `route-external-command-argument-assembly-and-replacement-gram`
> **Class**: `design`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Route external command argument assembly and replacement grammar through one adapter
> **Why**: Duplicated rg argument construction drifts when flags or capture syntax change
> **Source**: `review 2026-12-24T00:26:51Z`, occurrence 1 of 3

### Captured: Share summary formats and mode literals through named helpers (1/3): score pending
> **Key**: `share-summary-formats-and-mode-literals-through-named-helpers`
> **Class**: `design`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Share summary formats and mode literals through named helpers
> **Why**: Copied output strings and string switches must change together
> **Source**: `review 2026-12-24T00:26:51Z`, occurrence 1 of 3

### Captured: Delete dead JSON events and record fields instead of carrying them (1/3): score pending
> **Key**: `delete-dead-json-events-and-record-fields-instead-of-carrying`
> **Class**: `design`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Delete dead JSON events and record fields instead of carrying them
> **Why**: Unused parsing branches and record members mislead future schema changes
> **Source**: `review 2026-12-24T00:26:51Z`, occurrence 1 of 3

### Captured: Check caller cancellation before reporting a subprocess timeout (1/3): score pending
> **Key**: `check-caller-cancellation-before-reporting-a-subprocess-timeo`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Check caller cancellation before reporting a subprocess timeout
> **Why**: A cancelled caller must not be reported as a timeout
> **Source**: `review 2026-12-24T00:26:51Z`, occurrence 1 of 3

### Captured: Keep shared helper diagnostics free of a single caller's command name (1/3): score pending
> **Key**: `keep-shared-helper-diagnostics-free-of-a-single-caller-s-comm`
> **Class**: `design`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Keep shared helper diagnostics free of a single caller's command name
> **Why**: A reusable helper should not hardcode one consumer's name
> **Source**: `review 2026-12-24T00:26:51Z`, occurrence 1 of 3

### Captured: Use a nullable parser mode instead of a real enum value as the unset sentinel (1/3): score pending
> **Key**: `use-a-nullable-parser-mode-instead-of-a-real-enum-value-as-th`
> **Class**: `design`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Use a nullable parser mode instead of a real enum value as the unset sentinel
> **Why**: A real mode value used as unset blocks explicit selection and confuses conflict checks
> **Source**: `review 2026-12-24T00:26:51Z`, occurrence 1 of 3

### Captured: Multidimensional array creation in performance-sensitive code (1/3): score pending
> **Key**: `multidimensional-array-creation-in-performance-sensitive-cod`
> **Class**: `design`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Multidimensional array creation in performance-sensitive code
> **Why**: T[,] locals and fields get no bounds-check elimination in the JIT. A flat T[] or a jagged T[][] indexes faster. Restructuring changes every site, and interop layouts need the rectangle. Report-only with no fix.
> **Source**: `https://raw.githubusercontent.com/EgorBo/BlazingFastDotnet/main/SKILL.md (multidimensional arrays)`, occurrence 1 of 3

### Captured: Interlocked.MemoryBarrier where only one-way ordering is needed (1/3): score pending
> **Key**: `interlocked-memorybarrier-where-only-one-way-ordering-is-nee`
> **Class**: `design`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Interlocked.MemoryBarrier where only one-way ordering is needed
> **Why**: Volatile.ReadBarrier and WriteBarrier (.NET 10+) cost far less than a full fence on ARM64. The analyzer cannot prove the needed ordering. Reopen when a site shows load-load or store-store only.
> **Source**: `https://raw.githubusercontent.com/EgorBo/BlazingFastDotnet/main/SKILL.md (contention on shared state)`, occurrence 1 of 3

