# Rule Details: Package Port Parity
*Updated: 2026-12-10T14:48:17Z*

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

