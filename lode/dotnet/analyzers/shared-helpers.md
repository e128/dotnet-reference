# Shared Analyzer Helpers

*Updated: 2026-12-30T18:47:34Z*

`src/E128.Analyzers` and `src/E128.Analyzers.CodeFixers` keep one class per
shared concern. A new rule or fix calls an existing helper before it writes a
local copy. The analyzer assembly holds no Workspaces reference. The fixer
assembly reaches the analyzer internals through `InternalsVisibleTo`.

## Analyzer Helpers

| Helper | Contract |
| --- | --- |
| `MetadataTypes.Unsafe` | The single owner of the `System.Runtime.CompilerServices.Unsafe` metadata name. |
| `MetadataTypes.Find` | Returns every type with the metadata name. Survives an ambiguous reference. |
| `MetadataTypes.Contains` | True when a symbol is one of the resolved types. |
| `MetadataTypes.HasMethod` | True when any type with the metadata name declares a method with the given name. |
| `MetadataTypes.RegisterForType` | Registers one syntax action per type that carries the metadata name. An ambiguous name registers every match, so the rule still runs. A bound symbol matches one type, so a report cannot duplicate. |
| `MetadataTypes.TryRegisterForTypes` | Resolves the names at compilation start and registers one syntax action with the merged types. Returns false and registers nothing when any name fails to resolve, so a rule that needs several types skips them together. One overload takes a single name, the other a name array. Discard the return with `_ =` when the rule has no further bail work. |
| `SyntaxTokenScan.ContainsAny` | True when any identifier token in the compilation equals one of the supplied strings. Use at compilation start to skip action registration when a required identifier is absent. |
| `SyntaxTokenScan.ContainsPrefix` | True when any identifier token in the compilation starts with the prefix. Use only when the diagnostic requires a method or type name with that prefix. |
| `SyntaxTokenScan.ContainsSuffix` | True when any identifier token in the compilation ends with the suffix. Use only when the diagnostic requires a method or type name with that suffix. |
| `OptionReader.ReadInt` | Reads one bounded integer config option. A missing, malformed, or below-minimum value yields the fallback. Code fixers read their caps through it too. |
| `TypeSymbols.UnwrapNullable` | Returns `T` for a `Nullable<T>` argument. |
| `TypeSymbols.DerivesFrom` | True when a type is the base type or inherits from it. A null base type matches nothing. |
| `TypeSymbols.DerivesFromAny` | True when a type or one of its base types is any type in a candidate array. |
| `TypeSymbols.FindBaseNamed` | Returns the type or base type that is the named top-level type, or null. |
| `TypeSymbols.DerivesFromNamed` | True when a type or one of its base types is the named top-level type. |
| `TypeSymbols.Matches` | True when a type equals a target. A null target matches nothing. |
| `TypeSymbols.MatchesOriginalDefinition` | True when the original definition of a type equals a target definition. |
| `TypeSymbols.IsNamed` | True when a type has the given simple name and namespace. A nested type matches only when `requireTopLevel` is false. |
| `TypeSymbols.WalkBaseTypes` | Walks the type and its base chain against a predicate. `includeSelf: false` starts at the direct base type. |
| `TypeSymbols.FindBaseType` | Returns the first type in the base chain that matches the predicate, or null. |
| `TypeSymbols.Implements` | True when a type is, or implements, a target interface. A null interface matches nothing. |
| `NameofChecks.IsInsideNameof` | True when a node sits inside a `nameof` operator. The semantic model separates the operator from a method with the same name. A rule about a member's runtime effect stays silent there. |
| `SyntaxWriteChecks.IsWriteTarget` | True when an expression is assigned, incremented, decremented, or passed by `ref` or `out`. Parentheses are ignored. |
| `SyntaxWriteChecks.IsAssignmentTarget` | True when an expression is only the left side of an assignment. |
| `SyntaxBoundary.IsInsideNestedFunction` | True when a node sits inside a lambda or local function before the walk reaches the boundary. |
| `SyntaxBoundary.DescendantsOutsideNestedFunctions` | Returns the descendants of a node without entering a lambda or local function body. The nested function node itself is returned. `includeSelf` also returns the start node. |
| `SyntaxBoundary.CountStatementsOutsideNestedFunctions` | Counts the statements below a node and stops at a lambda or local function. A local function statement counts as one statement. |
| `SyntaxBoundary.SingleLambdaParameter` | Returns the parameter of a lambda that declares exactly one parameter. |
| `SyntaxBoundary.FindContainingMember` | Finds the containing member, accessor, or local function. Skips anonymous functions and stops at a type declaration. |
| `SyntaxBoundary.FindInnermostFunction` | Finds the closest function boundary, including a lambda or anonymous method. |
| `BoundOptionsTypeResolver.Resolve` | Resolves the options type for `Bind`, `BindConfiguration`, and `Configure<T>`. E128257 and E128421 share it. |
| `FixedPrimitiveSizes.TryGet` | Returns the byte size of a primitive with a platform-independent size. Pointer-sized types do not match. |
| `JsonLiterals` | Checks JSON literals and token boundaries for both appsettings readers. |
| `CollectionComparers` | Finds the comparer passed when code constructs a dictionary or set. E128475 and E128476 share it. |
| `OverloadTwin` | Checks for a matching method overload. E128461 and E128462 share it. |
| `OperationUnwrapper.Conversions` | Strips every enclosing conversion, implicit or explicit. |
| `OperationUnwrapper.NonUserDefinedConversions` | Strips every enclosing conversion that binds no user-defined operator. |
| `OperationUnwrapper.IdentityOrReferenceConversions` | Strips every enclosing identity or reference conversion. |
| `OperationUnwrapper.ImplicitConversions` | Strips every enclosing implicit conversion. |
| `OperationUnwrapper.ImplicitNonUserDefinedConversions` | Strips every enclosing implicit conversion that binds no user-defined operator. |
| `OperationUnwrapper.ParentPastConversions` | Walks outward and returns the first parent that is not a conversion. |
| `OperationUnwrapper.OutermostConversion` | Walks outward and returns the outermost enclosing conversion, or the operation itself. `ConversionWalkTests` fails a private method that only walks conversions. |
| `OperationUnwrapper.ParentPastIdentityConversions` | Walks outward and returns the first parent that is not an identity conversion. |
| `ArgumentLookup.At` | Returns the argument bound to the parameter at an ordinal, or null. It reads the parameter, so a named argument that reorders the source still matches. |
| `ArgumentLookup.Named` | Returns the argument bound to the parameter with the given name, or null. |
| `SymbolAttributes.Has` | True when a symbol carries an attribute of exactly the given class. A null attribute type matches nothing. |
| `AsyncSiblingRules.Analyze` | Shared detection for a blocking call that has an async sibling on the same receiver. The caller supplies the receiver resolver and the sibling lookup. |
| `EnumConstants` | Enum constant normalization, the power-of-two test, and the `[Flags]` test. E128245 and E128246 share it. `TryNormalize` owns the guard that rejects a null, string, char, or bool constant. |
| `InterfaceMembers.Implements` | True when a method implements an interface member, including an explicit implementation. An interface or delegate method returns false. |
| `InterfaceMembers.ImplementsMember` | True when the containing type maps some interface member to the method. |
| `NameSuffixes.Matches` | True when a name ends with a suffix at an uppercase-letter position. |
| `ByteSizeType.Is` | True for a type named `ByteSize`, whatever its namespace. A namespace move must not break the exemption or the cast rule. |
| `ReturnTypes.Get` | Returns the return type of a method or the type of a property. |
| `ReadOnlyCollectionExposure.Find` | Takes an operation and its containing symbol, not a diagnostic context. Returns the location of a mutable `List` or `Dictionary` field or property that a member exposes as a read-only interface. Unwraps `Task<T>` and `ValueTask<T>`. `MutableCollectionKind` selects the collection. |
| `MutableCollectionCatalog` | One list of mutable collection types, their kind, the read-only interface name that replaces each, and the display template. The exposure rule and the read-only return rules both read it. |
| `PragmaWarningDirectives.Warning` | Enumerates each `#pragma warning` directive with its trivia. `IsDisable` classifies it. The suppression rules share it. |
| `PathNamePatterns` | One path-name classifier. `IsPathName` gates a parameter name, `IsPathCliName` adds the CLI terms, and `Classify` returns `File`, `Directory`, or `Ambiguous`. |
| `DiskIoCatalog.FileMethodKinds` | One map from a `System.IO.File` method name to its `IoKind`. The write, read, and factory predicates derive from it. |
| `TaskTypes.IsTaskOrValueTask` | True for `Task` and `ValueTask`, including their generic forms. It takes an `ITypeSymbol` and returns false for null. |
| `TaskTypes.IsTaskOrTaskOfT` | True for `Task` and `Task<T>` by name and namespace. `ValueTask` does not match. `TaskSymbols.IsTask` is different: it matches only the non-generic `Task` symbol. |
| `DisposableTypes.IsDisposable` | True for a type that implements the disposable or async-disposable interface, unless it is a task. |
| `Blittability.IsBlittable` | True when a type copies as a raw bit pattern. A struct that holds a bool or decimal returns false. |
| `TrackerReference` | Reads `e128_tracked_ref_pattern` and matches a work-item reference. A regex timeout counts as no match, so the rule still reports. |
| `InvocationNames.GetName` | Returns the called method name text for `Type.Method(...)` and a bare `Method(...)`. A generic invocation such as `Method<int>(...)` returns the simple name. |
| `PartialMembers.IsImplementationPart` | True when a symbol is the implementing source symbol of a partial method, partial property, or a parameter of one. A member-level symbol rule calls it first and skips the event, so one logical member reports once. |
| `IndexedForLoop.TryMatch` | Matches `for (var i = 0; i < source.Length; i++)` and returns the variable, bound owner, and body. |
| `SpanElementType.TryGet` | Reads the element type of a one-dimensional array, a `Span<T>`, or a `ReadOnlySpan<T>`. Returns whether the value is a span. The two-argument call matches one span type only. |
| `ReflectionTargets.TryGet` | Resolves the type a reflection lookup runs against: `typeof(T)`, `value.GetType()`, or a local initialized from either. A parameter stays unresolved. |
| `XunitTestHelper.IsAssertType` | True for `Xunit.Assert`. The test-quality rules share it. |
| `XunitTestHelper.HasSkipArgument` | True when a xUnit fact or theory attribute names a skip property. E128105 and E128428 share it. |
| `OutOfRepoResolverAssertionAnalyzer.SkipMembers` | The xUnit skip call names. E128105 and E128428 share it. |
| `Unsafe.OwnerInvocation.TryMatch` | Binds a named call and confirms its containing type is one of the owner types. |
| `Namespaces.Equals` | True when the namespace chain equals a dotted name, ending at the global namespace. |
| `AttributeArguments.IsInside` | True when the node or an ancestor is an attribute argument. |
| `TaskWhenAllCalls.IsWhenAll` | True for a bound `Task.WhenAll` call on the given task type. |
| `InitializerAssignments.Assigns` | True when an object initializer assigns the named property. `GetAssignedName` reads the left side. |
| `ExpressionUnwrapper.Parentheses` | Strips enclosing parentheses. |
| `ExpressionUnwrapper.ParenthesesAndCasts` | Strips parentheses and explicit casts. |
| `ExpressionUnwrapper.ParenthesesAndAwaits` | Strips parentheses, then enclosing awaits. |
| `ExpressionUnwrapper.Receiver` | Returns the receiver of a member-access invocation. |
| `LoopContext.FindEnclosingLoopBody` | Returns the loop body that runs once per iteration. A loop header, a lambda, or a local function returns null. |
| `LoopContext.FindEnclosingLoop` | Returns the enclosing loop statement. |
| `LoopContext.IsInsideLoopBody` | True when the node runs once per iteration. A `for` initializer or a `foreach` source does not count. A `for` condition and incrementor do count. |
| `LoopContext.IsWithinAnyLoop` | True for any enclosing loop, including a header. Stops at a method, constructor, accessor, operator, or local function. |
| `LoopContext.IsWithinLoopInSameFunction` | True for any enclosing loop, including a header. Also stops at a lambda or anonymous method. |
| `LoopContext.IsWithinLoopBeneath` | True when a loop sits between the node and a scope node. No function ends the walk. |
| `LoopContext.IsWithinLoopOrOutsideMethod` | True for any enclosing loop, or when no method declaration encloses the node. A lambda or local function does not end the walk. |
| `LoopContext.HasConstantBound` | True when the nearest `for` loop has a compile-time constant bound. |
| `LoopContext.ReferencesLoopVariable` | True when the node reads a value that changes per iteration. |
| `LoopContext.ContainsWaitCall` | True when the loop body waits between iterations. |
| `LoopContext.IsUnboundedLoopCall` | True when a member call runs once per iteration with no constant bound and no wait, on the target receiver type. |
| `FipsSymbolHelpers.IsType` | Delegates to `TypeSymbols.IsNamed`. The FIPS rules keep the name for readability. |
| `FipsSymbolHelpers.ArgumentAt` / `FipsSymbolHelpers.ArgumentNamed` | Forward to `ArgumentLookup`. Two code fixers still call them. New code calls `ArgumentLookup`. |
| `FipsSymbolHelpers.ResolveInitializer` | Returns the initializer that every read sees, or null. It resolves a readonly field that no constructor writes. It also resolves a local that nothing writes through assignment, `ref`, `out`, a writable `ref` alias, or an address escape. E128133 shares it. |
| `ExceptionScope.IsInsideTryWithCatch` | True when a node sits inside the try block of a try statement whose catch list is not empty. The walk stops before the boundary node. |
| `LocalTargets.FromCreation` | Resolves the local symbol assigned by an object creation, through either its variable declarator or a simple-assignment parent. |
| `FileReadMethods.Contains` | True when a `System.IO.File` member reads a file. The TOCTOU and process-output rules share the set. |
| `EndpointMapMethods` | The minimal API endpoint mapping method names. E128281 and E128432 share the list. |
| `HttpContentChain.RootName` | The leftmost receiver identifier of a content chain. `HttpBodyReadWithoutSizeBoundAnalyzer` and its fixer share it. |
| `CryptoFactorySuggestion` | The structured factory rewrite for E128142. One implementation serves the message and the fix. |
| `EnclosingBody`, `StatementExits`, `ExclusiveBranches`, `DisposeCalls`, `LoopCount`, `InModifierHelper` | Body, control-flow, disposal, count, and modifier queries. |
| `TaskDelegateConversions` | Delegate conversion queries and the discarded-task scan. E128280 and E128297 share it. |
| `CommandSetAction` | Resolves `Command.SetAction` and its non-generic Task overload. |
| `AngleSharpCollections` | Classifies an AngleSharp collection call as static or live. E128076 and E128298 share it. |
| `ConstantSources` | Classifies a literal, byte array, base64 call, or static storage with a constant initializer. |
| `PostQuantumImportSinks` | The post-quantum type-name table and the private-key import sink test. |
| `AssertionDelegates` | True for a lambda argument to `Xunit.Assert.ThrowsAsync` or `ThrowsAnyAsync`. |
| `FrameworkTypes.ResolveUnique` | Resolves a metadata name when exactly one type matches. |
| `InvokedCall` | Reads the call name, receiver, and location from an invocation. `GetNameLocation` returns the location of the method name only. |
| `TaskSymbols` | Resolves task and value-task symbols for the async rules. `IsTask` matches only the non-generic `Task`. |
| `SecurityCryptoFacts` | Caches framework cryptography type and method classifications. |
| `WordSplitter` | Splits identifier names into words for secret and template checks. |
| `SecretNameMatcher` | Classifies secret-like names for the security rules. |
| `ReceiverAssignments` | Finds assignments on the same receiver. It strips conversions through `OperationUnwrapper`. |
| `DisposalSymbols` | Resolves disposable contracts and checks own `Dispose(bool)` calls. `FileMetadataName` and `IsFileFactory` classify a `System.IO.File` factory. `IsThis` matches the current instance through identity and reference conversions. |
| `TypeVisibility` | Reports whether a type is externally visible. |
| `FrameworkRequiresUnsealed` | Matches classes that framework or benchmark rules require unsealed. |
| `DiRegistrationNames.Lifetimes` | The `AddSingleton`, `AddScoped`, and `AddTransient` names. The two concrete-type DI rules and the E128035 fix read this one set. |
| `DiRegistrationNames.MarkerInterfaces` | The disposable interface metadata names that the DI rules and fixers share. |
| `PostQuantumImportSinks.SigningMethods` | The RSA and DSA signing method names. E128379 and the post-quantum migration rule read this one set. |
| `NumericValue` | Reads numeric constants. `IsNumericZero` accepts any numeric zero, `IsInt32Zero` only an `int` zero, and `IsDefaultValueConstant` also accepts `false` and `'\0'`. |
| `AnonymousFunctions` | Syntax queries for a lambda or an anonymous method. |
| `AsyncContextSyntaxHelper`, `AsyncContractGuard` | The async-sibling rules share them. The first decides whether a call already sits in an async function. The second skips an override with no async sibling. |
| `BlockScope` | Returns the body one analysis reads: a lambda body for a callback node, the member body otherwise. |
| `ClosedHierarchy` | The derivation analysis behind the `closed` modifier rules, plus the closed hierarchy case list. A compilation with a friend assembly is skipped. |
| `ConstantStringValue` | Resolves an expression to a string written in source through a literal, a `const`, or a single-assignment initializer. |
| `ExpressionTreeContext` | True for syntax that compiles to an expression tree. |
| `FipsForbiddenTypes`, `FipsTypeClassifier` | The forbidden FIPS type set and the cached per-type verdict. E128071 and E128148 share them, so one type gets one report. |
| `FrameworkAssemblyIdentity` | Decides whether an assembly ships with the framework by its public key token, not its name. |
| `RefUsage` | True when a call result is used as a reference, so a value copy cannot replace it. |
| `ThreadingInvocationSyntax`, `ThreadingRuleAssertions`, `ThreadingRuleScopes`, `ThreadingRuleSymbols` | Syntax, assertion, function-boundary, and symbol queries for the E128301 through E128318 threading rules. |
| `UnionRuleIds`, `UnionTypes` | The union assembly rule IDs, which the fixer project links, and the C# union form recognizer. |
| `SwitchCaseCoverage` | Reads the case types that a switch expression or statement covers. The union switch rules share it. |

## Code Fix Helpers

| Helper | Contract |
| --- | --- |
| `E128CodeFixProviderBase` | Owns the batch fix-all provider and the root fetch. Override `RegisterFixesAsync` for the normal shape. |
| `FixSyntax.Await` / `FixSyntax.WrapAwaitReceiver` | Build an await and wrap it when the replaced node is a receiver. Every fixer uses the pair. |
| `E128CodeFixProviderBase.RegisterNodeFix` | Resolves `Diagnostics[0]`, finds the node, type-tests it, and registers through `CodeFixRegistration`. An optional `canFix` predicate declines before registration, so no-op actions never appear. A guard that must compute a value for the fix keeps its own preamble. |
| `E128NoOpCodeFixProvider` | Base for an intentional no-op fixer: no fix-all provider and an empty register. |
| `FixSyntax.GetRootAndSemanticModelAsync` | Returns the root and semantic model, or null when the root is null. |
| `FixSyntax.AnchorLeadingTrivia` | Returns the leading whitespace of the anchor node, with a four-space fallback. |
| `CodeFixRegistration.Register` | Registers an action with its mandatory equivalence key. One overload takes a changed document, the other a changed solution. |
| `UsingDirectives.AddIfMissing` | Adds a top-level using in sorted position, or returns the root unchanged. |
| `UsingDirectives.EnsureAddedAsync` | Async form. Fetches the root and applies `AddIfMissing`. |
| `FixSyntax.InsertFieldAsFirstMember` | Inserts a member at the head of a type with the following member's indent and one blank line. |
| `FixSyntax.ReplaceStatementFromText` | Parses replacement statement text and keeps the original trivia. |
| `FixSyntax.BuildFieldName` | Builds a `_lowerSuffix` field name from receiver text, with a fallback when no letter remains. |
| `FixSyntax.HasMemberNamed` | True when a field, and optionally a property or method, has the name. |
| `FixSyntax.PromoteContainingMethod` | Adds `async` to the method that holds an await and promotes its return type to `Task` or `Task<T>`. |
| `FixSyntax.ReplaceLoopAsync` | Replaces the loop and adds the namespace that the replacement needs. |
| `FixSyntax.WrapInTryCatchAsync` | Wraps a statement in a try block with one typed catch clause and a catch body. |
| `TryFinallyWrapHelper.TryGetWrapRegion` | Returns the enclosing block and the acquisition index, or false when the block is absent or a `goto` crosses the region. |
| `TryFinallyWrapHelper.WrapAfterAsync` | Moves every statement after the acquisition into a try block and adds the supplied cleanup statements to a finally clause. |
| `PragmaDirectives.Build` | Builds a pragma warning directive line for a keyword and an error-code list. |
| `FixSyntax.LastIndentation` | Returns the last whitespace trivia anywhere in the list, or an empty string. |
| `FixSyntax.TrailingWhitespace` | Returns the last trivia when it is whitespace, or an empty list. |
| `FixSyntax.ParenthesizeIfNeeded` | Parenthesizes a non-primary expression. It is the only receiver parenthesis rule. A fixer calls it, not a private copy. |
| `FixSyntax.CanAwaitAt` | True when the nearest enclosing function is async and C# allows an await at the node. It is the await guard for a fix that keeps the method signature. A fix that promotes a sync method calls `FixSyntax.IsAwaitBlockedAt` instead. |
| `FixSyntax.CanRemoveStatement` | True when the statement sits in a statement list and carries no directive trivia. |
| `FixSyntax.RemoveStatementAsync` | Removes a statement and its trivia. Gate it with `CanRemoveStatement`. |
| `FixSyntax.IsSimpleReceiver` | True for a name, a member access, `this`, or `base`, which a fix can repeat with no side effect. |
| `FixSyntax.TrimAttributeSuffix` | Removes a trailing `Attribute` from an attribute type name. |
| `FixSyntax.UniqueName` | Scans only the supplied scope. Returns the base name or adds the first free numeric suffix from 2. |
| `FixSyntax.LocalNameScope` | Returns the enclosing member, or the compilation unit for a top-level statement. |
| `FixSyntax.FormatCap` | Formats a numeric cap as a C# literal with underscore digit separators. |
| `FixSyntax.IndexInto` | Builds an element access on a target that `ParenthesizeIfNeeded` guards. |
| `FixSyntax.MemberIndentation` | Returns the member indent, or four spaces. |
| `FixSyntax.LineBreak` | Returns the end-of-line trivia of the member, or `\n`. |
| `ReadOnlyCollectionFix.AppendAsReadOnlyAsync` | Appends `.AsReadOnly()` to a returned collection and keeps its trivia. |
| `DiRegistrationFix.RewriteToGenericAsync` | Rewrites a DI registration to the two-type-argument overload. A null method name keeps the existing name. |
| `RegexLiteralFix.TryGetPattern` | Reads the pattern value from the first positional string argument of a `GeneratedRegex` attribute. |
| `RegexLiteralFix.ApplyRewriteAsync` | Applies a pattern rewrite to a `GeneratedRegex` literal and re-emits it with quotes and escapes. |
| `LoopHoistHelper.TryHoistExpression` | Hoists one loop-invariant expression into a unique `var` local before the loop and rewrites the expression to the identifier. Declines a non-block loop parent, a discarded result, a read local written inside the loop, and a name that cannot be freed. |
| `LoopHoistHelper.TryHoistDeclaration` | Moves a single-variable local declaration from inside the loop to before it, keeping the variable name. Declines a reassigned or captured local and a colliding name. |
| `LoopHoistHelper.PickUniqueName` | Returns the first free base name. Checks declarations, parameters, designations, `foreach` variables, catch variables, and in-scope symbols. |
| `AsyncSiblingCodeFixHelper` | The shared async-sibling rewrite: rename to the `Async` member, await it, and promote the containing method. |
| `CryptoFactorySuggestion.ForCreation` | The structured factory rewrite for E128142. `Display` builds the message text, so report and fix cannot drift. |

## Invariants

- One helper name has one contract. Do not reuse a helper whose boundary differs.
  `FindEnclosingLoopBody` treats a `for` condition as a header.
  `IsInsideLoopBody` treats it as body work. Pick by the question, not by shape.
- A helper stays `internal static`. Never widen a public API to share code.
- A helper reads the same table as the analyzer. A private copy drifts in silence.
  `RuleTableCopyTests` fails when two `static readonly` string tables hold the
  same set of three or more entries.
- Every `internal static` class has a catalog row here, in
  [Rule-Local Helpers](rule-local-helpers.md), or in the fixer helper decisions.
  `HelperCatalogTests.EveryHelperClassIsCatalogued` fails a class that has none.
- A fix helper returns a changed document or declines at registration. It never
  offers an action that leaves the document unchanged.
- Name an unwrap by its contract. `OperationUnwrapper` owns the operation
  conversion strips, one method per conversion filter. `EnclosingParentheses`
  walks outward, and `StripParentheses` accepts a null.
  `AnalyzerStructureTests.NoPrivateUnwrapHelper` bans a private method named
  `Unwrap`, because the bare name hid 24 copies of the same loop.
- A code fixer calls `FixSyntax` for shared syntax logic. It never calls the
  internals of another fixer.

## Related

- [Summary](summary.md): reading order and shared invariants
- [Rule-Local Helpers](rule-local-helpers.md): helpers that serve one rule and its fix
- [Code Fix Patterns](code-fix-patterns.md): decision list, tables, fix-all
- [Code Fix Techniques](code-fix-techniques.md): edit APIs
- [Analyzer Performance](performance.md): cost rules
