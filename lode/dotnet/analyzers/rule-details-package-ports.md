# Rule Details: Package Ports
*Updated: 2026-12-06T00:46:04Z*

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

## Parity Records

Each source case maps to one E128 test. Every test passes.

### E128275

| Source case | E128 test |
| ----------- | --------- |
| Awaited statement | `Reports_WhenTheResultIsAwaitedAsAStatement` |
| Discard assignment | `Reports_WhenTheResultIsAssignedToADiscard` |
| ConfigureAwait statement | `Reports_WhenConfigureAwaitDiscardsTheResult` |
| Extension method | `Reports_WhenAnAuthorizeAsyncExtensionDiscardsTheResult` |
| Stored result | `Silent_WhenTheResultIsStoredInAVariable` |
| Declared variable named `_` | `Silent_WhenTheVariableIsNamedUnderscore` |
| Returned task | `Silent_WhenTheResultIsReturned` |
| Custom `AuthorizeAsync` | `Silent_WhenACustomAuthorizeAsyncRuns` |

### E128276

| Source case | E128 test |
| ----------- | --------- |
| Parameterless constructor | `Reports_WhenTheParameterlessConstructorIsUsed` |
| Qualified constructor | `Reports_WhenTheQualifiedConstructorIsUsed` |
| Target-typed constructor | `Reports_WhenTheTargetTypedConstructorIsUsed` |
| Derived type | `Silent_WhenTheTypeIsDerived` |
| Initializer | `Silent_WhenTheCreationCarriesAnInitializer` |
| Type alias | `Silent_WhenATypeAliasNamesTheType` |
| Fix the unqualified form | `CodeFix_ReplacesTheUnqualifiedConstructor` |
| Fix the qualified form | `CodeFix_KeepsTheQualifiedType` |
| Fix the target-typed form | `CodeFix_ReplacesTheTargetTypedConstructor` |

### E128277

| Source case | E128 test |
| ----------- | --------- |
| Property assignment | `Reports_WhenThePropertyAssignmentOmitsTheSlash` |
| Object initializer | `Reports_WhenTheObjectInitializerOmitsTheSlash` |
| Target-typed `Uri` | `Reports_WhenTheTargetTypedUriOmitsTheSlash` |
| Root path | `Silent_WhenTheUriHasARootPath` |
| Trailing slash | `Silent_WhenTheUriPathEndsWithASlash` |
| Non-constant URI | `Silent_WhenTheUriIsNotConstant` |
| Custom `BaseAddress` | `Silent_WhenACustomTypeDefinesBaseAddress` |

## Related

- [Porting Third-Party Rules](porting-third-party-rules.md)
- [Rule Details](rule-details.md)
- [Analyzer Packages](../analyzers.md)
- [Analyzer Package Ports](../../decisions/analyzer-package-ports.md)
