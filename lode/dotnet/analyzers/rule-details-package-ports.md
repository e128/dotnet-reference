# Rule Details: Package Ports
*Updated: 2026-12-05T18:45:03Z*

Detection shapes for the three rules ported from third-party packages on
2026-12-05. The README carries the user-facing description. This page records
the detector decisions and the divergences from the source rules.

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

## Related

- [Porting Third-Party Rules](porting-third-party-rules.md)
- [Rule Details](rule-details.md)
- [Analyzer Packages](../analyzers.md)
- [Analyzer Package Ports](../../decisions/analyzer-package-ports.md)
