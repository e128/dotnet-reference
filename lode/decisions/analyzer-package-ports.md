# Analyzer Package Ports
*Updated: 2026-12-06T18:34:28Z*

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

## E128286: Created disposable is never disposed

- Source: IDisposableAnalyzers 4.0.8, rule IDISP001, MIT.
- URL: https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP001.md
- The rule reads a local creation, either an object creation or a factory
  invocation, and scans the containing method for an ownership transfer.
- A dispose call, a using statement, a using on `x.ConfigureAwait(false)`, a
  return, a direct argument, a field or local assignment, an initializer, and a
  capture each clear the report.
- A `Task` or `ValueTask` local and a service-provider resolution stay silent.
  The source package also treats both as owned elsewhere.
- The rule skips a test compilation through `XunitTestHelper.IsTestCompilation`.
- The narrow shape clears all ten pugworks IDISP001 suppressions, because each
  local is passed to an owner or disposed in a finally block.
- IDisposableAnalyzers stays installed, so IDISP001 is `none` with E128286 as
  the owner.

## E128287: Created disposable is discarded

- Source: IDisposableAnalyzers 4.0.8, rule IDISP004, MIT.
- URL: https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP004.md
- The rule reports an expression statement whose top-level expression creates a
  disposable. A creation nested in another call stays silent.
- The narrow shape clears all three pugworks IDISP004 suppressions. The
  `Terminal.Initialize()` call assigns to a discard, so it is not a bare
  expression statement.
- A `Task` or `ValueTask` result stays silent, because a discarded task has a
  compiler and threading owner.
- The rule skips a test compilation through `XunitTestHelper.IsTestCompilation`.
- A creation used as the receiver of another call, such as
  `new Resource().Use()`, stays silent. The top-level expression is the
  invocation.
- IDisposableAnalyzers stays installed, so IDISP004 is `none` with E128287 as
  the owner.

## E128288: Injected disposable is disposed

- Source: IDisposableAnalyzers 4.0.8, rule IDISP007, MIT.
- URL: https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP007.md
- The rule reports a direct dispose or a `using` expression on a by-value
  parameter. A field assigned from a parameter, a local alias, an `out`
  parameter, and a `ref` parameter stay silent.
- The narrow shape clears all seven pugworks IDISP007 suppressions, because
  each disposes a field or a property. One view model owns a transient watcher
  held in a primary constructor parameter. That site names E128288 as the
  owner.
- The rule skips a test compilation through `XunitTestHelper.IsTestCompilation`.
- IDisposableAnalyzers stays installed, so IDISP007 is `none` with E128288 as
  the owner.

## E128289: Disposed instance is returned

- Source: IDisposableAnalyzers 4.0.8, rule IDISP011, MIT.
- URL: https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP011.md
- The rule reports a direct return of a local or parameter that a using scope,
  a using declaration, or an explicit dispose releases before the caller gets
  the value.
- A return inside a nested lambda or local function stays silent. The narrow
  shape clears all four pugworks IDISP011 suppressions, because each returns
  from an arrow-bodied local function.
- The rule skips a test compilation through `XunitTestHelper.IsTestCompilation`.
- IDisposableAnalyzers stays installed, so IDISP011 is `none` with E128289 as
  the owner.

## E128290: Task returned from a using scope

- Source: IDisposableAnalyzers 4.0.8, rule IDISP013, MIT.
- URL: https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP013.md
- The rule reports a direct return of a task call whose receiver is the using
  local. The source rule reports any return inside the scope.
- An awaited return, a task on another receiver, and a return inside a nested
  function stay silent.
- The rule skips a test compilation through `XunitTestHelper.IsTestCompilation`.
- IDisposableAnalyzers stays installed, so IDISP013 is `none` with E128290 as
  the owner.

## E128291: Reference type in finalizer context

- Source: IDisposableAnalyzers 4.0.8, rule IDISP023, MIT.
- URL: https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP023.md
- The rule walks a destructor body, or a `Dispose(bool)` body outside the
  `if (disposing)` branch.
- A value-type access, a P/Invoke call, a `Dispose(bool)` call, and a `Marshal`
  or `NativeMemory` call stay silent.
- The rule skips a test compilation through `XunitTestHelper.IsTestCompilation`.
- IDisposableAnalyzers stays installed, so IDISP023 is `none` with E128291 as
  the owner.

## Related

- [Decision Records](summary.md): how to use this page
- [Porting Third-Party Rules](../dotnet/analyzers/porting-third-party-rules.md)
- [Rule Details: Package Ports](../dotnet/analyzers/rule-details-package-ports.md)
