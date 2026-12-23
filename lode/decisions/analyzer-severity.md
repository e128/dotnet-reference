# Analyzer Error Severity
*Updated: 2026-12-22T23:59:00Z*

A rule that defaults to `DiagnosticSeverity.Error` breaks a consumer build. `AnalyzerStructureTests.ErrorSeverityIsAllowlisted` freezes the list of such rules. A new Error rule fails the test until its ID joins the list and this page records the reason.

## FIPS Policy Set

The FIPS cryptography policy is a hard gate. These rules ship at Error:

- E128071 and E128075: release 1.66.0 moved both to Error as FIPS policy. A predictable random source in a security context counts as a FIPS defect.
- E128142 through E128151: the FIPS rule family. Each rule ships at Error from its first release.

## Non-FIPS Exceptions

Each exception below shipped at Error in a released version. A lower default is a breaking change for a consumer that treats the rule as a gate, so the default stays.

- E128021: an `in` modifier on a `ref struct` parameter. It shipped at Error in its first release.
- E128050: a duration value in a numeric type instead of `TimeSpan`. It shipped at Error in its first release.
- E128059: an interface method parameter that the implementation never reads. It shipped at Error in its first release.
- E128063: a mid-name underscore in a private static member, left by an IDE1006 rename. It shipped at Error and stays silent in test code.
- E128080: a data size value in a numeric type instead of `ByteSize`. It shipped at Error in its first release.
- E128094: a `#pragma warning disable` before a file-scoped namespace. It shipped at Error in its first release.
- E128156: a certificate validation callback that accepts every certificate. It disables TLS server authentication, so it is a security gate.
- E128178: two members that map to one JSON property name. System.Text.Json throws at run time on the collision.
- E128379: RSA use where a post-quantum algorithm is available. It shipped at Error as a security policy rule.

## Add an Error Rule

1. Confirm that policy demands a hard gate, not a preference.
2. Add the ID to the frozen list in `tests/Architecture.Tests/AnalyzerStructureTests.Severity.cs`.
3. Add a bullet with the reason to this page.

Related: [Decision Records](summary.md) explains how to use this page.
