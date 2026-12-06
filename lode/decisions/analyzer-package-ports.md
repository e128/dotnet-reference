# Analyzer Package Ports
*Updated: 2026-12-06T17:52:16Z*

Eleven rules from the analyzer package reviews are reimplemented as E128 rules.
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

## E128281: Endpoint without authorization

- Source: DotnetSecurityAnalyzers 0.3.0, rule DSA001, MIT.
- URL: https://github.com/abdulrahman-haroon/dotnet-security-analyzers/blob/main/docs/rules/DSA001.md
- The rule recognizes MVC authorization attributes by symbol and unknown filter
  attributes by the name words `Authoriz`, `Permission`, and `Access`.
- A minimal API endpoint mapped on a variable, an argument, or an arbitrary
  `IEndpointRouteBuilder` stays silent, because the caller may protect it.
- The fix adds `[Authorize]` to the action or controller, adds
  `[AllowAnonymous]`, or appends `RequireAuthorization()` or `AllowAnonymous()`.
- DotnetSecurityAnalyzers is not installed, so no `none` entry is needed.

## E128282: Hardcoded JWT signing key

- Source: DotnetSecurityAnalyzers 0.3.0, rule DSA003, MIT.
- URL: https://github.com/abdulrahman-haroon/dotnet-security-analyzers/blob/main/docs/rules/DSA003.md
- The rule follows a local and a `readonly` field through the initializer. A
  reassigned local and a mutable field stay silent.
- E128165 owns a credential-named literal. E128282 owns the key construction.
  A credential-named source may report both, at the literal and at the key.
- No code fix applies, because a secret store is a deployment choice.

## E128283: Weakened security cookie

- Source: DotnetSecurityAnalyzers 0.3.0, rule DSA005, MIT.
- URL: https://github.com/abdulrahman-haroon/dotnet-security-analyzers/blob/main/docs/rules/DSA005.md
- The rule matches `CookieBuilder` by symbol. A `CookieOptions` value and an
  unrelated type with the same property names stay silent.
- The fix writes `true` or `CookieSecurePolicy.Always`.

## E128284: Secret in appsettings

- Source: DotnetSecurityAnalyzers 0.3.0, rule DSA006, MIT.
- URL: https://github.com/abdulrahman-haroon/dotnet-security-analyzers/blob/main/docs/rules/DSA006.md
- The source package ships a build props that adds `appsettings*.json` as
  `AdditionalFiles`. The E128 package ships no props, so the consumer adds each
  file to `AdditionalFiles`.
- The reader accepts comments and a trailing comma, and it keeps the value span
  for the report location.

## E128285: Hardcoded password argument

- Source: DotnetSecurityAnalyzers 0.3.0, rule DSA007, MIT.
- URL: https://github.com/abdulrahman-haroon/dotnet-security-analyzers/blob/main/docs/rules/DSA007.md
- E128165 owns a connection-string password literal and a named argument that
  binds a credential name. E128285 owns the positional password argument on
  `NetworkCredential` and `UserManager<T>`.
- The rule skips a call inside an `IsDevelopment()`, `IsEnvironment`, or
  `isDevelopment` guard.

## Related

- [Decision Records](summary.md): how to use this page
- [Porting Third-Party Rules](../dotnet/analyzers/porting-third-party-rules.md)
- [Rule Details: Package Ports](../dotnet/analyzers/rule-details-package-ports.md)
