# DiscardedAuthorizationResult Port Record
*Updated: 2026-12-05T18:45:03Z*

## Source

- Package: SecuritySharp.Analyzers 5.3.1
- Rule: SES1513
- Docs: https://github.com/glennawatson/RoslynCommonAnalyzers/blob/main/docs/rules/SES1513.md
- License: MIT
- Original severity: Warning

## Target

- Rule ID: E128275
- Category: E128-Security
- Severity: Warning
- Code fix: no
- Analyzer: `src/E128.Analyzers/Security/DiscardedAuthorizationResultAnalyzer.cs`
- Tests: `tests/E128.Analyzers.Tests/DiscardedAuthorizationResultAnalyzerTests.cs`

## Clean-Room Checklist

- [x] Read the source rule docs, not the source implementation.
- [x] Wrote the tests from the documented cases.
- [x] Implemented the detector with the E128 helpers and symbol checks.
- [x] Compared the report span with the source rule.
- [x] Recorded every intentional divergence.
- [x] Confirmed that the source package is not installed, so no `none` entry is needed.
- [x] Added the README rule row and section.
- [x] Recorded the source package, version, license, and URL in
      [analyzer-package-ports.md](../../../lode/decisions/analyzer-package-ports.md).

## Source Examples

The source doc reports a bare await statement, a `_ =` discard, and a
`.ConfigureAwait(false)` statement. It stays silent for a stored result, a
declared variable named `_`, and a returned task. It also covers extension
methods whose first parameter is `IAuthorizationService`.

## Parity Matrix

| Source case | E128 test | Result |
| ----------- | --------- | ------ |
| Awaited statement | `Reports_WhenTheResultIsAwaitedAsAStatement` | pass |
| Discard assignment | `Reports_WhenTheResultIsAssignedToADiscard` | pass |
| ConfigureAwait statement | `Reports_WhenConfigureAwaitDiscardsTheResult` | pass |
| Extension method | `Reports_WhenAnAuthorizeAsyncExtensionDiscardsTheResult` | pass |
| Stored result | `Silent_WhenTheResultIsStoredInAVariable` | pass |
| Declared variable named `_` | `Silent_WhenTheVariableIsNamedUnderscore` | pass |
| Returned task | `Silent_WhenTheResultIsReturned` | pass |
| Custom `AuthorizeAsync` | `Silent_WhenACustomAuthorizeAsyncRuns` | pass |

## Divergences

- None. The E128 rule treats an unresolved `_` as a discard. A declared
  variable named `_` resolves to a storage symbol and stays silent.
- The source package is not installed. If it lands later, set SES1513 to `none`
  with E128275 as the owner.
