# Rule Details: Package Ports
*Updated: 2026-12-06T18:34:28Z*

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

### E128281

| Source case | E128 test |
| ----------- | --------- |
| Unprotected controller action | `Reports_ForEveryActionOnAnUnprotectedController` |
| Plain class named Controller | `Reports_ForAPlainClassNamedController` |
| One unprotected action | `Reports_OnlyTheActionWithoutAnAttribute` |
| Authorize on controller | `Silent_WhenTheControllerHasAuthorize` |
| AllowAnonymous action | `Silent_WhenTheActionAllowsAnonymous` |
| Base controller | `Silent_WhenABaseControllerHasAuthorize` |
| Custom Authorize attribute | `Silent_WhenACustomAttributeDerivesFromAuthorize` |
| Authorization filter | `Silent_WhenAnAuthorizationFilterAttributeIsPresent` |
| Unrelated filter | `Reports_WhenOnlyAnUnrelatedFilterIsPresent` |
| Non-action methods | `Silent_ForMethodsThatAreNotActions` |
| Global fallback | `Silent_WhenGlobalProtectionCoversControllers` |
| MapControllers protection | `Silent_WhenMapControllersRequiresAuthorization` |
| Null fallback | `Reports_WhenTheFallbackPolicyIsNull` |
| Non-controllers | `Silent_ForClassesThatAreNotControllers` |
| Map on the app | `Reports_ForEndpointsMappedOnTheApp` |
| Chain protection | `Silent_WhenTheChainRequiresAuthorization` |
| Handler attribute | `Silent_WhenTheHandlerHasAnAuthorizationAttribute` |
| Protected group | `Silent_WhenTheGroupRequiresAuthorization` |
| Unprotected group | `Reports_ForEndpointsOnAnUnprotectedGroup` |
| Builder elsewhere | `Silent_WhenTheBuilderComesFromElsewhere` |
| Fallback covers minimal APIs | `Silent_WhenAFallbackPolicyCoversMinimalApis` |
| MVC-only protection | `Reports_WhenOnlyMvcIsProtected` |

### E128282

| Source case | E128 test |
| ----------- | --------- |
| String literal | `Reports_WhenTheKeyComesFromAStringLiteral` |
| Constant | `Reports_WhenTheKeyComesFromAConstant` |
| Base64 literal | `Reports_WhenTheKeyComesFromABase64Literal` |
| Byte array and UTF-8 literal | `Reports_WhenTheKeyComesFromAByteArrayOrUtf8Literal` |
| Local and readonly field | `Reports_WhenTheKeyPassesThroughALocalOrReadonlyField` |
| Reassigned local | `Silent_WhenTheLocalIsReassigned` |
| Mutable field | `Silent_WhenTheFieldIsMutable` |
| Value from elsewhere | `Silent_WhenTheKeyComesFromElsewhere` |

### E128283

| Source case | E128 test |
| ----------- | --------- |
| HttpOnly false | `Reports_WhenHttpOnlyIsFalse` |
| SecurePolicy None | `Reports_WhenSecurePolicyIsNone` |
| Object initializer | `Reports_WhenAnObjectInitializerWeakensTheCookie` |
| Safe values | `Silent_WhenTheCookieUsesTheSafeValues` |
| Non-constant value | `Silent_ForAValueThatIsNotConstant` |
| CookieOptions | `Silent_ForPlainResponseCookieOptions` |
| Unrelated type | `Silent_ForAnUnrelatedTypeWithTheSamePropertyNames` |

### E128284

| Source case | E128 test |
| ----------- | --------- |
| Connection-string password | `Reports_ForAConnectionStringPassword` |
| Secret-suffix keys | `Reports_ForCredentialNamedKeys` |
| Comments and trailing commas | `Reports_WhenTheJsonCarriesCommentsAndTrailingCommas` |
| Placeholders | `Silent_ForPlaceholdersAndNonSecrets` |
| Development and other files | `Silent_ForOtherFiles` |
| Broken JSON | `Silent_ForBrokenJson` |

### E128285

| Source case | E128 test |
| ----------- | --------- |
| NetworkCredential | `Reports_WhenNetworkCredentialGetsAPasswordLiteral` |
| Identity methods | `Reports_WhenIdentityMethodsGetPasswordLiterals` |
| Local and readonly field | `Reports_WhenThePasswordPassesThroughALocalOrReadonlyField` |
| Value from elsewhere | `Silent_WhenTheValueComesFromConfigurationOrAParameter` |
| Named argument | `Silent_WhenTheArgumentIsNamed` |
| Unrelated method | `Silent_ForAnUnrelatedMethodWithAStringArgument` |
| Development guard | `Silent_InsideADevelopmentCheck` |
| Unrelated manager | `Silent_ForAnUnrelatedManagerWithAPasswordParameter` |

### E128286

| Source case | E128 test |
| ----------- | --------- |
| Unused created local | `Reports_WhenTheCreatedLocalIsNeverDisposed` |
| Unused factory result | `Reports_WhenAFactoryResultIsNeverDisposed` |
| Explicit dispose | `Silent_WhenTheLocalIsDisposed` |
| Dispose in a finally block | `Silent_WhenTheLocalIsDisposedInAFinally` |
| Using statement | `Silent_WhenTheLocalIsUsedInAUsingStatement` |
| Returned local | `Silent_WhenTheLocalIsReturned` |
| Direct argument | `Silent_WhenTheLocalIsPassedAsAnArgument` |
| Field assignment | `Silent_WhenTheLocalIsAssignedToAField` |
| Capture | `Silent_WhenTheLocalIsCaptured` |
| Parameter alias | `Silent_WhenTheInitializerIsNotACreation` |
| Non-disposable type | `Silent_WhenTheTypeIsNotDisposable` |

### E128287

| Source case | E128 test |
| ----------- | --------- |
| Discarded creation | `Reports_WhenAnObjectCreationIsDiscarded` |
| Discarded factory result | `Reports_WhenAFactoryResultIsDiscarded` |
| Discarded stream factory | `Reports_WhenAStreamFactoryResultIsDiscarded` |
| Nested argument | `Silent_WhenTheCreationIsAnArgument` |
| Discard assignment | `Silent_WhenTheCreationIsAssignedToADiscard` |
| Using statement | `Silent_WhenTheCreationIsUsedInAUsingStatement` |
| Stored local | `Silent_WhenTheCreationIsStored` |
| Non-disposable type | `Silent_WhenTheTypeIsNotDisposable` |
| Non-disposable invocation | `Silent_WhenTheInvocationReturnsANonDisposable` |

### E128288

| Source case | E128 test |
| ----------- | --------- |
| Direct dispose | `Reports_WhenAParameterIsDisposed` |
| Async dispose | `Reports_WhenAParameterIsDisposedAsynchronously` |
| Using statement | `Reports_WhenAParameterIsUsedInAUsingStatement` |
| Await using statement | `Reports_WhenAParameterIsUsedInAnAwaitUsingStatement` |
| Field assigned from a parameter | `Silent_WhenAFieldAssignedFromAParameterIsDisposed` |
| Local alias | `Silent_WhenALocalAliasIsDisposed` |
| Out parameter | `Silent_WhenAnOutParameterIsDisposed` |
| Ref parameter | `Silent_WhenARefParameterIsDisposed` |
| Using declaration alias | `Silent_WhenAUsingDeclarationAliasesTheParameter` |
| Interface parameter | `Reports_WhenTheParameterTypeIsAnInterface` |

### E128289

| Source case | E128 test |
| ----------- | --------- |
| Using statement | `Reports_WhenAUsingStatementReturnsTheLocal` |
| Using declaration | `Reports_WhenAUsingDeclarationReturnsTheLocal` |
| Explicit dispose | `Reports_WhenAnExplicitDisposePrecedesTheReturn` |
| Await using declaration | `Reports_WhenAnAwaitUsingDeclarationReturnsTheLocal` |
| Using expression | `Reports_WhenAUsingExpressionReturnsTheParameter` |
| New value | `Silent_WhenTheReturnCreatesANewValue` |
| Return outside the scope | `Silent_WhenTheReturnIsOutsideTheUsingScope` |
| Field | `Silent_WhenAFieldIsReturned` |
| Nested function | `Silent_WhenTheReturnIsInsideANestedFunction` |
| Undisposed local | `Silent_WhenTheLocalIsNotDisposed` |
| Conditional dispose | `Silent_WhenTheDisposeIsConditional` |

### E128290

| Source case | E128 test |
| ----------- | --------- |
| Using statement return | `Reports_WhenAUsingStatementReturnsATask` |
| Using declaration return | `Reports_WhenAUsingDeclarationReturnsATask` |
| Using expression return | `Reports_WhenAUsingExpressionReturnsATask` |
| Awaited return | `Silent_WhenTheTaskIsAwaited` |
| Another receiver | `Silent_WhenTheReturnedTaskUsesAnotherReceiver` |
| Non-task value | `Silent_WhenTheReturnedValueIsNotATask` |
| Nested function | `Silent_WhenTheReturnIsInsideANestedFunction` |
| Return outside the scope | `Silent_WhenTheReturnIsOutsideTheUsingScope` |

### E128291

| Source case | E128 test |
| ----------- | --------- |
| Reference field read | `Reports_WhenTheFinalizerReadsAReferenceField` |
| Reference method call | `Reports_WhenTheFinalizerCallsAMethodOnAReferenceField` |
| Value field read | `Silent_WhenTheFinalizerReadsAValueField` |
| `Dispose(false)` call | `Silent_WhenTheFinalizerCallsDisposeFalse` |
| P/Invoke call | `Silent_WhenTheFinalizerCallsAPInvokeMethod` |
| `Marshal` call | `Silent_WhenTheFinalizerCallsMarshal` |
| Safe disposing branch | `Silent_WhenDisposeBoolTouchesReferencesInsideTheDisposingBranch` |
| Unsafe disposing path | `Reports_WhenDisposeBoolTouchesReferencesOutsideTheDisposingBranch` |
| Value field outside the branch | `Silent_WhenDisposeBoolTouchesAValueFieldOutsideTheDisposingBranch` |
| No disposing branch | `Reports_WhenDisposeBoolHasNoDisposingBranch` |

## Related

- [Porting Third-Party Rules](porting-third-party-rules.md)
- [Rule Details](rule-details.md)
- [Analyzer Packages](../analyzers.md)
- [Analyzer Package Ports](../../decisions/analyzer-package-ports.md)
