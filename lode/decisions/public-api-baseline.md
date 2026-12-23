# Public API Baseline
*Updated: 2026-12-23T15:44:12Z*

## Context

Every analyzer assembly references `Microsoft.CodeAnalysis.PublicApiAnalyzers`.
That includes `E128.Analyzers`, `E128.Analyzers.CodeFixers`, and
`E128.Analyzers.Union`. Each project carries `PublicAPI.Shipped.txt` and
`PublicAPI.Unshipped.txt`.

`RS0016` (add a public symbol to the declared API) and `RS0017` (declare a
removed public symbol) are both `error` in `.globalconfig`.

## Decision

The public API surface of each analyzer assembly is a gated baseline.
A public symbol with no row fails the build with `RS0016`. A row that names no
public symbol fails the build with `RS0017`.

## Layout

- `E128.Analyzers/PublicAPI.Shipped.txt` holds the released base rows that
  matched the assembly.
- `E128.Analyzers/PublicAPI.Unshipped.txt` holds every remaining public base
  symbol, and every public symbol added since a release.
- `E128.Analyzers.CodeFixers/PublicAPI.Unshipped.txt` holds every public fixer
  type and member. Its `Shipped.txt` holds only the header until a release
  promotes a row.
- `E128.Analyzers.Union/PublicAPI.Unshipped.txt` holds every public union type
  and member. Its `Shipped.txt` holds only the header until a release promotes
  a row.

The baselines stay separate because each assembly has its own public surface.
The fixer assembly owns the code fix providers. The union assembly owns the
union rules.

## Maintenance

- Add a new public type or member row to the owning project's
  `PublicAPI.Unshipped.txt`. The `RS0016` message gives the exact row text.
- Remove or replace a stale row when a public symbol changes. The `RS0017`
  message names the stale row. The existing `*REMOVED*` convention records a
  renamed shipped symbol in `PublicAPI.Unshipped.txt`.
- Add a new row to `E128.Analyzers.CodeFixers` for a new fixer type, and to
  `E128.Analyzers.Union` for a new union rule type.
- Get maintainer approval before you rename or remove a shipped public type.
  `AGENTS.md` and `.claude/rules/auto-approvals.md` own that rule.

## Verification

An added public type fails the union build with `RS0016`. A fake row fails the
fixer build with `RS0017`.

## Related

- [Analyzer Testing](../dotnet/analyzers/testing.md): descriptor and fixer test gates
- [Release Tracking](../dotnet/release-tracking.md): release metadata gate
- [Analyzer Authoring](../dotnet/analyzers/authoring.md): registration steps for a new rule
