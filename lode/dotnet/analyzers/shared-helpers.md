# Shared Analyzer Helpers

*Updated: 2026-12-16T15:29:13Z*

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
| `MetadataTypes.RegisterForType` | Registers one syntax action per type that carries the metadata name. An ambiguous name registers every match, so the rule still runs. A bound symbol matches one type, so a report cannot duplicate. |
| `MetadataTypes.TryRegisterForTypes` | Resolves the names at compilation start and registers one syntax action with the merged types. Returns false and registers nothing when any name fails to resolve, so a rule that needs several types skips them together. One overload takes a single name, the other a name array. Discard the return with `_ =` when the rule has no further bail work. |
| `SyntaxTokenScan.ContainsAny` | True when any identifier token in the compilation equals one of the supplied strings. Use at compilation start to skip action registration when a required identifier is absent. |
| `SyntaxTokenScan.ContainsPrefix` | True when any identifier token in the compilation starts with the prefix. Use only when the diagnostic requires a method or type name with that prefix. |
| `SyntaxTokenScan.ContainsAny` | True when any identifier token in the compilation equals one of the supplied strings. Use at compilation start to skip action registration when a required identifier is absent. |
| `SyntaxTokenScan.ContainsPrefix` | True when any identifier token in the compilation starts with the prefix. Use only when the diagnostic requires a method or type name with that prefix. |
| `OptionReader.ReadInt` | Reads one bounded integer config option. A missing, malformed, or below-minimum value yields the fallback. |
| `TypeSymbols.UnwrapNullable` | Returns `T` for a `Nullable<T>` argument. |
| `TypeSymbols.DerivesFrom` | Walks the base chain. A null base type matches nothing. |
| `TypeSymbols.Matches` | True when a type equals a target. A null target matches nothing. |
| `TypeSymbols.MatchesOriginalDefinition` | True when the original definition of a type equals a target definition. |
| `TypeSymbols.IsNamed` | True when a type has the given simple name and namespace. A nested type matches only when `requireTopLevel` is false. |
| `TypeSymbols.WalkBaseTypes` | Walks the type and its base chain against a predicate. `includeSelf: false` starts at the direct base type. |
| `TypeSymbols.FindBaseType` | Returns the first type in the base chain that matches the predicate, or null. |
| `TypeSymbols.Implements` | True when a type is, or implements, a target interface. A null interface matches nothing. |
| `SyntaxWriteChecks.IsWriteTarget` | True when an expression is assigned, incremented, decremented, or passed by `ref` or `out`. Parentheses are ignored. |
| `SyntaxWriteChecks.IsAssignmentTarget` | True when an expression is only the left side of an assignment. |
| `SyntaxBoundary.IsInsideNestedFunction` | True when a node sits inside a lambda or local function before the walk reaches the boundary. |
| `AsyncSiblingRules.Analyze` | Shared detection for a blocking call that has an async sibling on the same receiver. The caller supplies the receiver resolver and the sibling lookup. |
| `EnumConstants` | Enum constant normalization, the power-of-two test, and the `[Flags]` test. E128245 and E128246 share it. |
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
| `TaskTypes.IsTaskOrValueTask` | True for `Task` and `ValueTask`, including their generic forms. |
| `TaskTypes.IsTaskLike` | The `ITypeSymbol` form of `IsTaskOrValueTask`. |
| `DisposableTypes.IsDisposable` | True for a type that implements the disposable or async-disposable interface, unless it is a task. |
| `Blittability.IsBlittable` | True when a type copies as a raw bit pattern. A struct that holds a bool or decimal returns false. |
| `TrackerReference` | Reads `e128_tracked_ref_pattern` and matches a work-item reference. A regex timeout counts as no match, so the rule still reports. |
| `InvocationNames.GetName` | Returns the called method name text for `Type.Method(...)` and a bare `Method(...)`. A generic invocation such as `Method<int>(...)` returns the simple name. |
| `PartialMembers.IsImplementationPart` | True when a symbol is the implementing source symbol of a partial method, partial property, or a parameter of one. A member-level symbol rule calls it first and skips the event, so one logical member reports once. |
| `IndexedForLoop.TryMatch` | Matches `for (var i = 0; i < source.Length; i++)` and returns the variable, bound owner, and body. |
| `SpanElementType.TryGet` | Reads the element type of a one-dimensional array, a `Span<T>`, or a `ReadOnlySpan<T>`. Returns whether the value is a span. The two-argument call matches one span type only. |
| `ReflectionTargets.TryGet` | Resolves the type a reflection lookup runs against: `typeof(T)`, `value.GetType()`, or a local initialized from either. A parameter stays unresolved. |
| `XunitTestHelper.IsAssertType` | True for `Xunit.Assert`. The test-quality rules share it. |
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
| `LoopContext.HasConstantBound` | True when the nearest `for` loop has a compile-time constant bound. |
| `LoopContext.ReferencesLoopVariable` | True when the node reads a value that changes per iteration. |
| `LoopContext.ContainsWaitCall` | True when the loop body waits between iterations. |
| `LoopContext.IsUnboundedLoopCall` | True when a member call runs once per iteration with no constant bound and no wait, on the target receiver type. |
| `FipsSymbolHelpers.IsType` | Delegates to `TypeSymbols.IsNamed`. The FIPS rules keep the name for readability. |
| `FipsSymbolHelpers.ResolveInitializer` | Returns the initializer that every read sees, or null. It resolves a readonly field that no constructor writes. It also resolves a local that nothing writes through assignment, `ref`, `out`, a writable `ref` alias, or an address escape. E128133 shares it. |
| `ExceptionScope.IsInsideTryWithCatch` | True when a node sits inside the try block of a try statement whose catch list is not empty. The walk stops before the boundary node. |
| `LocalTargets.FromCreation` | Resolves the local symbol assigned by an object creation, through either its variable declarator or a simple-assignment parent. |
| `FileReadMethods.Contains` | True when a `System.IO.File` member reads a file. The TOCTOU and process-output rules share the set. |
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
| `InvokedCall` | Reads the call name, receiver, and location from an invocation. |
| `TypeHierarchy` | Shared base-type, constructed-type, and containment checks. |
| `TaskSymbols` | Resolves task and value-task symbols for the async rules. |
| `SecurityCryptoFacts` | Caches framework cryptography type and method classifications. |
| `WordSplitter` | Splits identifier names into words for secret and template checks. |
| `SecretNameMatcher` | Classifies secret-like names for the security rules. |
| `ReceiverAssignments` | Finds assignments on the same receiver and strips trivial wrappers. |
| `DisposalSymbols` | Resolves disposable contracts and checks own `Dispose(bool)` calls. |
| `TypeVisibility` | Reports whether a type is externally visible. |
| `FrameworkRequiresUnsealed` | Matches classes that framework or benchmark rules require unsealed. |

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
| `FixSyntax.ParenthesizeIfNeeded` | Parenthesizes a non-primary expression. |
| `FixSyntax.IndexInto` | Builds an element access on a target that `ParenthesizeIfNeeded` guards. |
| `FixSyntax.MemberIndentation` | Returns the member indent, or four spaces. |
| `FixSyntax.LineBreak` | Returns the end-of-line trivia of the member, or `\n`. |
| `ReadOnlyCollectionFix.AppendAsReadOnlyAsync` | Appends `.AsReadOnly()` to a returned collection and keeps its trivia. |
| `DiRegistrationFix.RewriteToGenericAsync` | Rewrites a DI registration to the two-type-argument overload. A null method name keeps the existing name. |
| `RegexLiteralFix.TryGetPattern` | Reads the pattern value from the first positional string argument of a `GeneratedRegex` attribute. |
| `RegexLiteralFix.ApplyRewriteAsync` | Applies a pattern rewrite to a `GeneratedRegex` literal and re-emits it with quotes and escapes. |
| `LoopHoistHelper.TryHoistExpression` | Hoists one loop-invariant expression into a unique `var` local before the loop and rewrites the expression to the identifier. Declines a non-block loop parent, a discarded result, a read local written inside the loop, and a name that cannot be freed. |
| `LoopHoistHelper.TryHoistDeclaration` | Moves a single-variable local declaration from inside the loop to before it, keeping the variable name. Declines a reassigned or captured local and a colliding name. |
| `LoopHoistHelper.PickUniqueName` | Returns the first base name that no member declarator, parameter, or in-scope symbol holds. No numeric fallback. |
| `CryptoFactorySuggestion.ForCreation` | The structured factory rewrite for E128142. `Display` builds the message text, so report and fix cannot drift. |

## Invariants

- One helper name has one contract. Do not reuse a helper whose boundary differs.
  `FindEnclosingLoopBody` treats a `for` condition as a header.
  `IsInsideLoopBody` treats it as body work. Pick by the question, not by shape.
- A helper stays `internal static`. Never widen a public API to share code.
- A helper reads the same table as the analyzer. A private copy drifts in silence.
- A fix helper returns a changed document or declines at registration. It never
  offers an action that leaves the document unchanged.
- Name a local unwrap by its contract. `UnwrapConversion` strips operation
  conversions, `EnclosingParentheses` walks outward, and `StripParentheses`
  accepts a null. A private method named `Unwrap` is banned by
  `AnalyzerStructureTests.NoPrivateUnwrapHelper`, because the bare name hid 24
  copies of the same loop.

## Related

- [Summary](summary.md): reading order and shared invariants
- [Code Fix Patterns](code-fix-patterns.md): decision list, tables, fix-all
- [Code Fix Techniques](code-fix-techniques.md): edit APIs
- [Analyzer Performance](performance.md): cost rules
