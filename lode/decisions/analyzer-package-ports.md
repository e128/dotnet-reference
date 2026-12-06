# Analyzer Package Ports
*Updated: 2026-12-06T13:29:10Z*

Six rules from the analyzer package reviews are reimplemented as E128 rules.
Each entry records the source package, version, license, and URL. The
implementation reads the published rule documentation, not the source code.

## E128275: Discarded authorization result

- Source: SecuritySharp.Analyzers 5.3.1, rule SES1513, MIT.
- URL: https://github.com/glennawatson/RoslynCommonAnalyzers/blob/main/docs/rules/SES1513.md
- The rule treats an unresolved `_` as a discard. A declared variable named `_`
  resolves to a storage symbol and stays silent.
- SecuritySharp.Analyzers is installed, so SES1513 is `none` with E128275 named
  as the owner.

## E128276: EventArgs.Empty

- Source: PerformanceSharp.Analyzers 5.3.1, rule PSH1022, MIT.
- URL: https://github.com/glennawatson/RoslynCommonAnalyzers/blob/main/docs/rules/PSH1022.md
- The fix keeps a written type qualification. For a target-typed `new()`, the
  fix writes `EventArgs.Empty` and adds `using System;` when it is absent.
- PerformanceSharp.Analyzers is installed, so PSH1022 is `none` with E128276 as
  the owner.

## E128277: HttpClient BaseAddress trailing slash

- Source: HttpClient.Resilience.Analyzers 0.1.216, rule HCR087, MIT.
- URL: https://github.com/georgepwall1991/HttpClient.Resilience.Analyzers/blob/main/docs/rules/HCR087.md
- The E128 rule skips a whole test compilation through
  `XunitTestHelper.IsTestCompilation`. The source rule skips test types,
  namespaces, and file paths. The E128 rule is narrower in test code.
- The E128 rule reports the URI construction, not the assignment statement.
- HttpClient.Resilience.Analyzers is installed, so HCR087 is `none` with E128277
  as the owner.

## E128278: Unawaited async call inside a using block

- Source: AsyncFixer 2.1.0, rule AsyncFixer04, Apache-2.0.
- URL: https://github.com/semihokur/AsyncFixer#asyncfixer04
- The rule scans statement expressions directly inside a using statement block.
  A statement inside a nested lambda, local function, or nested using stays
  silent, so one call reports once.
- AsyncFixer is not installed, so no `none` entry is needed.

## E128279: Nested task from TaskFactory.StartNew

- Source: AsyncFixer 2.1.0, rule AsyncFixer05, Apache-2.0.
- URL: https://github.com/semihokur/AsyncFixer#asyncfixer05
- The rule reports a direct single await and an implicit conversion to
  non-generic `Task`. A stored `Task<Task>` value and a double await stay
  silent. The source rule also reports a `.ConfigureAwait` chain. The E128 rule
  is narrower there.

## E128280: Task result discarded by a delegate conversion

- Source: AsyncFixer 2.1.0, rule AsyncFixer06, Apache-2.0.
- URL: https://github.com/semihokur/AsyncFixer#asyncfixer06
- The rule covers a lambda or anonymous method, not a method group. An async
  lambda stays silent, because the compiler reports CS8031 for the direct form.

## Related

- [Decision Records](summary.md): how to use this page
- [Porting Third-Party Rules](../dotnet/analyzers/porting-third-party-rules.md)
- [Rule Details: Package Ports](../dotnet/analyzers/rule-details-package-ports.md)
