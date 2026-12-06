# HttpClientBaseAddressTrailingSlash Port Record
*Updated: 2026-12-05T18:45:03Z*

## Source

- Package: HttpClient.Resilience.Analyzers 0.1.216
- Rule: HCR087
- Docs: https://github.com/georgepwall1991/HttpClient.Resilience.Analyzers/blob/main/docs/rules/HCR087.md
- License: MIT
- Original severity: Warning

## Target

- Rule ID: E128277
- Category: E128-Reliability
- Severity: Warning
- Code fix: no
- Analyzer: `src/E128.Analyzers/Reliability/HttpClientBaseAddressTrailingSlashAnalyzer.cs`
- Tests: `tests/E128.Analyzers.Tests/HttpClientBaseAddressTrailingSlashAnalyzerTests.cs`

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

The source doc reports a `BaseAddress` assignment on `HttpClient` when the value
is a constant absolute URI with a non-root path that does not end in `/`. It
stays silent for a root path, a trailing slash, a non-constant value, and a
custom `BaseAddress`. It also skips test code.

## Parity Matrix

| Source case | E128 test | Result |
| ----------- | --------- | ------ |
| Property assignment | `Reports_WhenThePropertyAssignmentOmitsTheSlash` | pass |
| Object initializer | `Reports_WhenTheObjectInitializerOmitsTheSlash` | pass |
| Target-typed `Uri` | `Reports_WhenTheTargetTypedUriOmitsTheSlash` | pass |
| Root path | `Silent_WhenTheUriHasARootPath` | pass |
| Trailing slash | `Silent_WhenTheUriPathEndsWithASlash` | pass |
| Non-constant URI | `Silent_WhenTheUriIsNotConstant` | pass |
| Custom `BaseAddress` | `Silent_WhenACustomTypeDefinesBaseAddress` | pass |

## Divergences

- The E128 rule skips a whole test compilation through
  `XunitTestHelper.IsTestCompilation`. The source rule skips test types,
  namespaces, and file paths. The E128 rule is narrower in test code.
- The E128 rule reports the URI construction, not the assignment statement.
- The source package is not installed. If it lands later, set HCR087 to `none`
  with E128277 as the owner.
