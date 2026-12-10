# Rule Details: Package Ports
*Updated: 2026-12-10T14:48:17Z*

Detection shapes for the rules ported from third-party packages. The README
carries the consumer-facing description. This page records the detector
decisions and the divergences from the source rules.

## E128275: Discarded authorization result

- Registers on `InvocationExpression` when `IAuthorizationService` resolves.
- Matches a method named `AuthorizeAsync` whose containing type is the interface.
- Matches an extension method whose reduced declaration has the interface as its
  first parameter.
- Walks the parent chain through parentheses, `await`, null suppression, and
  `.ConfigureAwait(...)`.
- Reports an expression statement or an assignment to `_` whose left symbol is
  not storage.
- A declared variable named `_` is storage. A returned task, a stored result,
  and a call argument stay silent.

## E128276: EventArgs.Empty

- Registers on `ObjectCreationExpression` and
  `ImplicitObjectCreationExpression` when `System.EventArgs` resolves.
- Skips a creation with an initializer.
- Reports when the type is exactly `System.EventArgs`.
- An explicit creation must name `EventArgs` at the rightmost identifier. A type
  alias stays silent.
- The fix rewrites the creation to `EventArgs.Empty`, keeps a written
  qualification, and adds `using System;` for a target-typed `new()`.

## E128277: HttpClient BaseAddress trailing slash

- Registers on `SimpleAssignmentExpression` when `HttpClient` and `Uri` resolve.
- Resolves the left symbol to `HttpClient.BaseAddress`.
- Reads a constant absolute URI from `new Uri("literal")`, a target-typed
  `new("literal")`, or a string literal.
- Reports when the path is not `/` and does not end in `/`.
- Skips a whole test compilation through `XunitTestHelper.IsTestCompilation`.
- Reports the URI construction.

## E128281: Endpoint without authorization

- Registers on `ClassDeclaration` when MVC resolves and on `InvocationExpression`
  when endpoint routing resolves.
- A controller class is public, named with the `Controller` suffix, not static,
  and not `[NonController]`.
- An action is a public instance method that is not abstract, not `[NonAction]`,
  and not an object override or `Dispose`.
- Authorization counts by base type, `IAuthorizeData`, `IAllowAnonymous`, an
  authorization filter, or a filter attribute whose name holds one of the three
  words.
- A minimal API map call is an extension method on `IEndpointRouteBuilder`. The
  receiver must be the `WebApplication` root or a route group.
- A stored or returned endpoint builder stays silent.
- The rule detects global protection by syntax name: `FallbackPolicy`,
  `SetFallbackPolicy`, `AuthorizeFilter` in `Filters.Add`, and
  `MapControllers().RequireAuthorization()`.

## E128282: Hardcoded JWT signing key

- Registers on an object creation whose type is `SymmetricSecurityKey`.
- Reads a string literal, a `const`, a base64 literal, a constant byte array,
  and a UTF-8 literal with `ToArray()`.
- Follows a local and a `readonly` field through the initializer. A reassigned
  local, a mutable field, a parameter, and a method result stay silent.

## E128283: Weakened security cookie

- Registers on `SimpleAssignmentExpression` when `CookieBuilder` resolves.
- Resolves the left property to `CookieBuilder.HttpOnly` or
  `CookieBuilder.SecurePolicy`.
- Reads a literal `false`, or the `None` field of `CookieSecurePolicy`.
- A non-constant value stays silent.

## E128284: Secret in appsettings

- Registers a compilation action and reads every `appsettings*.json`
  additional file.
- Skips `appsettings.Development.json` and any other file name.
- A connection-string password, a secret-suffix key, and a `Jwt` section `Key`
  report at the quoted value span.
- A placeholder, a URL, a path, a boolean, and a short value stay silent.

## E128285: Hardcoded password argument

- Registers on `ObjectCreationExpression` for `NetworkCredential` and on
  `InvocationExpression` for `UserManager<T>`.
- Reads the argument bound to a parameter whose name holds `password` but not
  `hash`.
- Skips a named argument, a parameter value, an empty value, a placeholder, and
  a call inside a Development guard.
- Follows a local and a `readonly` field through the initializer.

## E128286: Created disposable is never disposed

- Registers on `VariableDeclarator` when `IDisposable` or `IAsyncDisposable`
  resolves.
- Reads a local declaration whose initializer is an object creation or a
  factory invocation, including an awaited factory.
- Scans the containing method, accessor, local function, or lambda for a
  reference to the local.
- A dispose call, a using statement, a using on `x.ConfigureAwait(false)`, a
  return, a yield, a direct argument, a field or local assignment, an
  initializer, and a capture each clear the report.
- A `Task` or `ValueTask` local and a service-provider resolution stay silent.
- A non-creation initializer and a non-disposable type stay silent.
- The rule skips a test compilation through `XunitTestHelper.IsTestCompilation`.

## E128287: Created disposable is discarded

- Registers on `ExpressionStatement` when `IDisposable` or `IAsyncDisposable`
  resolves.
- Reads an object creation or an invocation whose type is disposable.
- A creation nested in an argument, a discard assignment, a using statement, and
  a stored local stay silent.
- A `Task` or `ValueTask` result stays silent.
- The rule skips a test compilation through `XunitTestHelper.IsTestCompilation`.

## E128288: Injected disposable is disposed

- Registers on `InvocationExpression` and `UsingStatement` when `IDisposable` or
  `IAsyncDisposable` resolves.
- Reads a parameterless `Dispose` or `DisposeAsync` call, or a `using`
  expression, whose receiver resolves to a by-value parameter.
- A field, a local alias, an `out` parameter, a `ref` parameter, and a `using`
  declaration stay silent.
- The rule skips a test compilation through `XunitTestHelper.IsTestCompilation`.

## E128289: Disposed instance is returned

- Registers on `ReturnStatement` when `IDisposable` or `IAsyncDisposable`
  resolves.
- Reads a direct identifier or member access of a local or parameter whose type
  is disposable.
- Finds a `using` statement, a `using` declaration, or an explicit dispose in
  the same block before the return.
- Stops at an anonymous function, local function, accessor, or method boundary.
- A conditional dispose, a field, a new value, and an undisposed local stay
  silent.
- The rule skips a test compilation through `XunitTestHelper.IsTestCompilation`.

## E128290: Task returned from a using scope

- Registers on `ReturnStatement` when `Task` or `ValueTask` resolves.
- Reads a direct invocation return whose result is `Task`, `Task<T>`,
  `ValueTask`, or `ValueTask<T>`.
- Resolves the using local from a `using` statement, a `using` expression, or a
  `using` declaration before the return in the same block.
- Stops at an anonymous function, local function, accessor, or method boundary.
- An awaited return and a task call on another receiver stay silent.
- The rule skips a test compilation through `XunitTestHelper.IsTestCompilation`.

## E128291: Reference type in finalizer context

- Registers on `DestructorDeclaration` and `MethodDeclaration`.
- A method qualifies when it is named `Dispose`, takes one `bool`, and has a
  body.
- The walker skips the `if (disposing)` branch. The rest of the method is
  finalizer context.
- A reference-type field, property, or invocation reports. A value type, a
  P/Invoke method, a `Dispose(bool)` call, and a `Marshal` or `NativeMemory`
  call stay silent.
- The rule skips a test compilation through `XunitTestHelper.IsTestCompilation`.


The parity records for each port family live in
[Rule Details: Package Port Parity](rule-details-package-ports-parity.md).

## Related

- [Porting Third-Party Rules](porting-third-party-rules.md)
- [Rule Details](rule-details.md)
- [Analyzer Packages](../analyzers.md)
- [Analyzer Package Ports](../../decisions/analyzer-package-ports.md)
