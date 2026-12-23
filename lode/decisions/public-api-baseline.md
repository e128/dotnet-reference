# Public API Baseline
*Updated: 2026-12-22T23:59:00Z*

## Context

`Microsoft.CodeAnalysis.PublicApiAnalyzers` runs only in `E128.Analyzers`. The
project carries `PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt`. The
release metadata gate compares rule IDs, categories, and severities. It does not
compare the public type surface.

`RS0016` (add a public symbol to the declared API) and `RS0017` (declare a
removed public symbol) are both `none` in `.globalconfig`.

## Decision

Keep both rules off until a generation pass rebuilds the baseline.

## Why

`RS0016` at error reports hundreds of public symbols that the unshipped file does
not list. The analyzer project exposes every analyzer type as public.

`RS0017` at error reports shipped rows for code fix providers that moved to
`E128.Analyzers.CodeFixers`. The shipped file still holds the old assembly
surface.

## Consequence

The author reviews a public API addition or removal. The build does not check
it. The descriptor tests cover rule metadata. They do not cover the public type
surface.

## Status

The 2026-12-22 hardening audit (finding A1-5) measured the baseline. 204 of 398 public analyzer types are absent from both files. The shipped file lists 132 code fix provider rows for types that moved to the fixer assembly. The 205 public fixer types have no baseline. No gate reads either file.

The generation pass stays unscheduled. It needs a baseline in three assemblies, and every concurrent rule change adds public types that a generated file would miss. A half-regenerated file looks authoritative and proves nothing, so both rules stay off.

Until the pass lands:

- Treat `PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt` as stale. Do not edit them for a new rule, and do not add `*REMOVED*` rows.
- Get maintainer approval before you rename or remove a shipped public type. `AGENTS.md` and `.claude/rules/auto-approvals.md` own that rule. No build step checks it.
- The authoring docs no longer tell a contributor to add a PublicAPI row.

## Next Step

Generate the missing unshipped rows, move the fixer rows to a baseline in the
fixer project, then set both rules to `error`. Verify with one added symbol and
one removed symbol.

## Related

- [Analyzer Testing](../dotnet/analyzers/testing.md): descriptor and fixer test gates
- [Release Tracking](../dotnet/release-tracking.md): release metadata gate
