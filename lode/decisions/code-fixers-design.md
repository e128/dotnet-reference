# Code Fixer Decisions: Design
*Updated: 2026-12-07T18:21:24Z*

Rationale removed from source comments. Each section names the type that carried it.
Read this page before you change or delete the matching check.

## AsyncDisposableWithoutDisposableCodeFixProvider
- Skips the generated Dispose method when the type already declares a parameterless Dispose. A type satisfies IDisposable through that member, and a second method with the same signature is CS0111.

## AsyncVoidCodeFixProvider
- Declines a method that overrides a base member or implements an interface explicitly. The inherited void return type cannot change in this declaration. As a result, the rewrite would produce CS0508 or CS0738.

## ByteSizeForDataSizeCodeFixProvider
- Offers no fix for a parameter default. A default value must be a compile-time constant, ByteSize.FromBytes is a method call, and a rewritten default gives CS1736.
- Resolves the ByteSize type from the compilation instead of hardcoding a namespace. The type has moved namespaces before, and a hardcoded name would stop compiling after another move.
- Wraps every initializer in a multi-declarator declaration. All declarators share the new type. As a result, an unwrapped initializer would assign an int to ByteSize.

## ConcreteOnlyDiRegistrationCodeFixProvider
- Declines a registration reached through `using static`. An unqualified call has no receiver to rewrite. As a result, a registered action would change nothing.
- Keeps a two-type-argument registration that passes a factory argument. A factory that builds from an argument produces something the container cannot reproduce from the type alone.

## DictionaryAsReadOnlyCodeFixProvider
- Expects the diagnostic on the returned expression, not on the return statement. The analyzer reports the expression, so FindNode returns the identifier or creation that the fix rewrites.

## DirectHttpClientInstantiationCodeFixProvider
- Leaves an object initializer untouched. The replacement is a factory call, and BaseAddress or Timeout set in the initializer would be dropped silently.
- Needs an instance context. The fix adds an instance field and a constructor parameter, which a static member cannot hold and a struct or record cannot take.
- Declines a field initializer, a property initializer, a constructor initializer, and a static lambda or local function. Each one runs without an instance, so the field is not reachable there.
- Reuses an existing factory field by symbol, not by type text. A nullable field is not reused, because the call would dereference null.
- Adds a field only when the name is free and the call sits outside a constructor. The type must also declare one public constructor or none. A second constructor would leave the field unassigned.
- Offers no fix-all. Two fixes in one type would each add the same field and parameter.
- Inserts the factory assignment as the first constructor statement. A later position would let an existing constructor statement call the rewritten method on a null field.
- Reuses an existing factory field only when each declared constructor assigns it from a parameter first. Only an inert assignment to an own field can come before. A constructor that chains with `this(...)` defers to its target. A type with no declared constructor never qualifies. A receiver other than `this` does not count.
- Declines a class that has a base type other than `object` unless the class is sealed and declares no override and no interface implementation. The base constructor runs before the derived constructor body. Virtual dispatch from it can reach the rewritten method, directly or through a derived class, with a null field.
- Looks the field name up at the creation site, not at the class brace. A parameter or local with the same name would capture the rewritten call.
- Declines a constructor that ends in an optional or `params` parameter. A required parameter cannot follow either.
- Finds the creation with the innermost node of a span tie, so a creation that is an argument or a collection element still matches.

## EnumIfElseChainCodeFixProvider
- Maps only an equality chain to case labels. An inequality chain would invert the logic when turned into a switch.
- Appends a break only to a section that does not already leave the switch. A break after a return or throw is unreachable code, which CS0162 reports.
- Takes the operand that is not the enum constant as the switch subject. Taking the left operand by position puts the constant in the subject of a reversed comparison, and every case label becomes unreachable.
- Identifies the enum member by its constant value, not by its type. A variable and a member share the enum type, and only the member is a compile-time constant.

## ExecuteScalarNullGuardCodeFixProvider
- Requires an enclosing statement. The rewrite declares a local beside the statement that reads it, and a field initializer gives that local no scope.
- Wraps a braceless embedded statement in a block. The generated local needs that block. This holds because returning the rewritten tree alone would leave the name undefined.

## FileSystemInfoEqualityCodeFixProvider
- Requires both operands to be a FileSystemInfo. The analyzer reports a comparison where either operand is one, but `.FullName` exists only when both are.

## ListAsReadOnlyCodeFixProvider
- Expects the diagnostic on the returned expression, not on the enclosing return or arrow clause. FindNode therefore returns the expression that the fix wraps.

## PrimaryConstructorBackingFieldCodeFixProvider
- Selects the field declaration and its references from tracked syntax nodes, not from a name search. Two types in one file can declare the same field name, and only the tracked nodes identify the right one.

## StaticNumericIncrementCodeFixProvider
- Rewrites only an increment in statement position. Interlocked returns the new value, which statement position discards, while a value position such as `var v = counter++` would change meaning.
- Declines to remove `static` when the mutation site is in a static member of a static class. An instance field is unreachable there. As a result, the removal would be worse than the original code.

## SyncOverAsyncCodeFixProvider
- Inserts an await only in an ordinary method. A lambda, local function, or property accessor cannot take the async modifier from this fix, and an await there does not compile.

## TaskRunAsyncLambdaCodeFixProvider
- Rewrites only a single-argument Task.Run call. A second argument such as a cancellation token would be dropped, and the work would stop observing cancellation.
- Inlines a block body only when the call is the awaited expression of a statement. A block that returns or yields stays untouched, because inlining would change the control flow.
- Declines a block-local name that resolves in the enclosing scope. The inlined block would collide with that symbol.

## TimeSpanForDurationCodeFixProvider
- Offers no fix for a parameter default. An int literal is not a TimeSpan constant. As a result, the rewrite gives CS1750, and `default` would change the default from seconds to zero.
- Declines a property initializer. The initializer is a number, and changing the property type alone leaves `= 5000` next to TimeSpan, which does not compile.

## UnionSwitchDiscardArmCodeFixProvider
- Declines a `var` arm and a `when`-guarded arm. A var arm binds a value, and a guarded arm would keep its guard on the null arm. As a result, the rewrite would break the arm expression.
- Adds an arm for every case type the switch does not handle before it writes the null arm. A discard-only switch that becomes a null-only switch reports CS8509, because the discard was the arm that made it exhaustive. Each added arm copies the discard arm's expression, so the behavior is unchanged.
- Reads a union case list through reflection on `ITypeSymbol.UnionCaseTypes`. The fixer assembly compiles against the 5.9 band, where the member does not exist. E128220 runs only on a 5.12 host, where the member is present. A host without it returns no case list, and the fix declines.
- Lists the leaves of a closed hierarchy from the current compilation. The `closed` modifier forbids a leaf in another assembly, so the walk is complete for that shape.
- Names the SS019 conflict in the fix title. SS019 asks for a default label. A union switch must not carry one. The title puts that decision in front of the reader when the fix applies.

## OptionsValidationCodeFixProvider
- Keeps the report on every shape. The attributes-present fact enables the fix only, so a registration without attributes keeps its warning.
- Carries the attributes-present fact on the diagnostic properties. The analyzer computes it once, and the fixer reads it instead of walking the options type again.
- Registers only when the options type carries an attribute derived from ValidationAttribute. ValidateDataAnnotations checks exactly those attributes, so the appended call is never decorative.
- Resolves the DataAnnotations and the hosting extension types by metadata name and requires the generic extension members. A compilation without the packages gets no fix instead of code that does not compile.
- Appends the two calls only when the last chain call produces an OptionsBuilder. A Configure registration returns the service collection, and the appended calls would fail to bind there.
- Binds the appended chain speculatively before it registers. A missing using directive or a shadowing method then means no fix instead of broken code.
- Adds no using directive. A file that registers options without importing Microsoft.Extensions.Options keeps its report.

## UnusedInterfaceParamCodeFixProvider
- Applies renames in sequence through SequentialRenameFixAllProvider. A batch fixer loses one of two edits in the same document when a rename touches the whole solution.
- Skips an underscore-prefixed name in the single-fix path. The fix-all path skips that name too. As a result, a single fix must not offer a rename to the same text.

## Declined fixes

Each rule below needs a human decision. A mechanical rewrite would change a
public contract, invent caller text, or pick an application value.

- E128045: The replacement depends on the logging stack and its dependency.
- E128046: Flattening the hierarchy changes the public type graph.
- E128167: The work-item reference is caller text that the fix cannot invent.
- E128169: The obsolete message states the migration path, which the maintainer owns.
- E128172: Rethrow, log, or narrow is a policy choice for a catch with a body. The empty-catch subset unwraps through SwallowedAssertionCodeFixProvider. That fixer declines when the only catch wraps a try whose parent is not a statement list. Removing the handler there would leave a try with no catch and no finally.
- E128173: The justification text is caller data that the fix cannot supply.
- E128174: Splitting the constructor changes the public signature.
- E128218: The scaffold adds a private enum and a transition method, then rewrites every plain bool co-write in the type. It declines a partial, generic, or record type, a name collision, and a co-write with more than one true.
- E128232: The replacement type comes from the caller, so the fix cannot infer it.
- E128236: The signal is the test's own event or task, which the fix cannot invent.
- E128237: Skip, delete, or repair the test is a maintainer decision.
- E128257: Changing the property accessibility alters the public contract.
- E128259: The rename needs a name that only the maintainer can approve.
- E128262: The remedy moves the HTTP concern to the caller, which changes the design.

Related: [Decision Records](summary.md) explains how to use this page.
