---
name: roslynk
description: >
  Use Roslynk for semantic inspection, navigation, diagnostics, and edits of C#
  and Razor files in the E128.Reference solution. Prefer it over rg, file reads,
  and dotnet build for compiler symbol questions.
---

# Roslynk

Roslynk is the repository-local Roslyn MCP server. It loads `E128.Reference.slnx`
and answers semantic questions from the compiler model.

## Start the Session

1. Call `mcp__roslynk__open_solution` with the absolute path to `E128.Reference.slnx`.
2. Reuse the returned `solutionId` for every later call.
3. Call `mcp__roslynk__get_solution_status` when the solution load is unclear.

Do not call `reload_solution` unless asked. A file watcher picks up edits.

## Route by Question

| Question | Tools |
| --- | --- |
| Find a type or member | `search_symbols`, `get_symbol`, `get_members` |
| Read a declaration | `get_symbol_body` |
| Find uses or callers | `find_references`, `find_implementations`, `get_callers`, `get_callees` |
| Map inheritance | `get_type_hierarchy` |
| Check compiler errors | `get_diagnostics` |
| Edit symbols | `find_reads`, `find_writes`, `rename_symbol`, `change_signature` |
| Apply a code action | `get_code_actions`, `apply_code_action`, `apply_code_fix` |
| Batch independent reads | `multi_query` |

Prefer `search_symbols` followed by `get_symbol_body` over reading a whole file.
Prefer `get_diagnostics` over a build for compile checks.
Use standard file tools for diffs, line-range reads, and non-code files.
Use `dotnet build` only for a final gate or an SDK-level problem.

## Local Tool

The tool version is pinned in `dotnet-tools.json`. All three harnesses start it
with `dotnet tool run roslynk -- stdio`. Run `dotnet tool restore` after a clone
or a manifest change.

Setup and verification live in `lode/infrastructure/roslynk-mcp.md`.
