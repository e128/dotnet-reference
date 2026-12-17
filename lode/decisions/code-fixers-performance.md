# Code Fixer Decisions: Performance
*Updated: 2026-12-17T18:02:49Z*

Rationale removed from source comments. Each section names the type that carried it.
Read this page before you change or delete the matching check.

## AggressiveOptimizationCodeFixProvider
- Hands the first attribute list's leading trivia to the next token. That list owns the member's doc comment and indentation, and removing it without the move would drop both.

## ChainedStringReplaceCodeFixProvider
- Formats the collapse character with SymbolDisplay.FormatLiteral. The character is a runtime value, and FormatLiteral restores the quotes and escapes that a character literal needs.
- Collapses a single-character search whose replacement does not contain that character into one `Replace` call. No new occurrence can form, so the loop would run once.
- Declines a replacement that contains the search character, because the loop would not terminate.

## ComparerSetCollectionCodeFixProvider
- Collapses one declaration and one single-Add loop into `[with(comparer), .. items]`. The set must not escape, and the analyzer already proves that with HasOnlyReadUses.
- Accepts a foreach whose body is exactly the Add statement and whose Add argument is the plain iteration variable. Extra statements in the body, a for or while fill, and an Add inside a lambda stay unfixed.
- Reads the language version from the syntax tree options. A `with` argument in a collection expression needs C# 15, so a compilation below C# 15 registers nothing. The fixer holds the version as `(LanguageVersion)1500`, because the Roslyn 5.9 build has no `CSharp15` member.
- Requires the fill loop to be a later sibling of the declaration in the same block. The source collection must be declared before the set. Declines when the set is read between the declaration and the loop, because that read would change meaning.
- Emits the target type through ToMinimalDisplayString when the declaration uses var. A collection expression has no type of its own, so the declaration needs an explicit type.
- Declines a fill loop that sits outside a statement list, such as a braceless `if` body. Removing the loop needs a statement list parent, and the gate runs before registration.

## ConcurrentDictionaryTryGetValueCodeFixProvider
- Requires a key with no invocation and no assignment. The key is evaluated once in the rewritten call, and a second evaluation would change the observable work of the branch.
- Requires a plain identifier receiver. The receiver appears once in the rewrite and once in each replaced read, and the out local name derives from the identifier.
- Replaces only the reads that run in the branch itself. A read inside a lambda or local function may run later, when the out local is out of scope, so such a shape stays unfixed.
- Declines when a member declarator already holds the derived out local name. No numeric fallback exists, because a silent rename would hide the collision.
- Offers no fix-all. Two reported conditions in one member would each emit the same out local declaration from one snapshot.

## ConcurrentDictionaryGetOrAddClosureCodeFixProvider
- Shares `GetOrAddFactoryCapture` with the analyzer, so the fix never registers for a call the analyzer rejects.
- Rewrites to the static `GetOrAdd<TArg>` overload with the captured value as the state argument. It requires one captured symbol, chooses a unique state parameter name, and rewrites each captured reference to that name.
- Declines multiple captured symbols because the state overload takes one argument, and declines named arguments because the rewrite emits positional arguments.

## DecimalGetBitsSpanCodeFixProvider
- Emits `System.Span<int>` rather than `var`, because `var bits = stackalloc int[4]` infers `int*`. The explicit type keeps the fix valid in a safe context.
- Declines a local in a loop, because E128109 bans stackalloc inside a loop. It also declines an async or iterator context.
- Allows only element access and `.Length` on the local. A returned, passed, or captured local would expose the stack span outside the method.
- Declines an explicit array type, a named argument, a local captured by a nested function, and a statement with directives or comments.

## DllImportToLibraryImportCodeFixProvider
- Rewrites only attributes whose arguments all translate. LibraryImport has no CharSet, CallingConvention, PreserveSig, ExactSpelling, or BestFitMapping argument.

## FileStreamUseAsyncCodeFixProvider
- Registers only when the member awaits asynchronous I/O on the receiving local. The signal is an awaited ReadAsync, WriteAsync, CopyToAsync, or FlushAsync call, or an await using statement that names the local. Without that signal, the flip changes open behavior and buys no payoff. The scan stops at a lambda and a local function.
- Accepts a lower-bound estimate for the awaited-call scan. A call that the rewrite misses leaves a synchronous caller, which keeps the original behavior.
- Flips a constant false useAsync literal and wraps the FileOptions argument with the Asynchronous bit. The type name comes from ToMinimalDisplayString, so a file without the import writes the qualified form.
- Appends a named argument only when the bound constructor owns the switch and the call omitted it. No current reported shape reaches that branch, because no FileStream constructor carries a default for useAsync or options.
- Requires a creation assigned to a local in the member. A field or property target outlives the rewrite, and the awaited-call scan cannot see the caller.

## HttpClientResponseHeadersReadCodeFixProvider
- Builds the options argument through the code action generator. The generator attaches the import annotation. As a result, the action adds the using and the simplifier shortens the name.

## ImmutableArrayCreateToArrayCodeFixProvider
- Leaves a call with an explicit type argument unfixed. An explicit argument can widen the result, and the rewrite infers the element type from the array.

## InlineInterpolatedThrowCodeFixProvider
- Returns the enclosing function type from the helper when the function returns a value. C# does not use `[DoesNotReturn]` for definite-return analysis, so a void helper call in a value-returning method would report CS0161.
- Uses an instance helper when the message reads an instance member. It declines when the message references a local, parameter, range variable, or type parameter, because the helper would not see those symbols.
- Declines async and iterator functions and by-reference returns. It also declines an interface type declaration, a throw outside a statement list, and a throw carrying a directive.
- Uses the minimal attribute name in scope and removes the `Attribute` suffix. A message without the namespace writes the fully qualified name.

## LargeStructByValueCodeFixProvider
- Adds `in` to the parameter and to each call-site argument that the language lets pass by reference. That argument is a local, a parameter, a field, an array element, or `this` inside a struct. MA0209 asks for `in` at every call site, and CS8156 rejects an expression, so the fix leaves an expression argument by value.
- Declines a return diagnostic, whose location is the method return type rather than a parameter. A return remedy depends on the caller contract.
- Declines a mutable struct type, including `T?` over a readonly struct. `in` on a mutable struct creates a defensive copy on every member access, and E128020 reports it.
- Declines a method that is visible outside the assembly. `in` changes the metadata signature, and a caller compiled against the old one fails at run time.
- Declines an `internal`, `protected internal`, or `private protected` method when the assembly carries `InternalsVisibleTo`. A friend assembly can call the method, and the fix cannot see its call sites.
- Declines a method when its containing type already has a method of the same name that would match after the fix. The sibling takes the same types and has `in`, `ref`, or `out` at the same place. The fix would cause CS0111 or CS0663.
- Accepts an aliasing hazard. The caller's variable replaces the copy, so a callee that writes the variable and then reads the parameter sees the new value. The write can reach a field, an array element, or a captured local.
- Keeps that hazard because the analyzer cannot prove which writes alias. A refusal on every field or array argument would remove most of the fix. Copy the parameter into a local before the write to avoid the hazard. Pass an expression or a copied local at the call site to keep the by-value call.
- Declines `partial`, `virtual`, `abstract`, `override`, `extern`, and `new`, because the signature change breaks another declaration that must match. The analyzer excludes `async` methods and iterators, where `in` is illegal.
- Declines a parameter that the body captures in a lambda, a local function, or a query expression. Declines a body that assigns, increments, or passes the parameter as `ref` or `out`. The modified value would otherwise escape the call as a copy of the caller's variable.
- Declines a method that any code uses outside an invocation argument, such as a method group or a delegate conversion. A `nameof` reference and a documentation comment reference are skipped and do not block the fix.
- Moves the leading trivia of the type onto the `in` token, so a wrapped parameter list keeps its indentation. A call-site argument gets the same move, unless it has a name colon.
- Stores each call site as a text span and finds the node again in the current root. A nested call, such as `Use(items[Use(x)])`, then keeps the inner `in`, because the edit reads the rewritten node.
- Offers no fix-all. The edit changes a second document, so a batch apply is not safe.

## LinearLookupInLoopCodeFixProvider
- Resolves every precondition in the registration hook and passes the loop statement into the action. A qualified receiver, such as `this.items`, and a loop outside a statement list register nothing, so a developer never sees a no-op action.
- Names the set local from the receiver identifier plus `Set`. The receiver must be a plain identifier, so the name always derives from one symbol.

## ListGetRangeCodeFixProvider
- Uses `ListGetRangeAnalyzer.TryMatchForEach` before registering a foreach fix. The analyzer and the fixer share one matcher, because the loop-source rewrite has the same resize guard as the indexer rewrite.
- Replaces only the foreach source with `CollectionsMarshal.AsSpan(list)` and adds the `System.Runtime.InteropServices` import when the name is not in scope. The loop body keeps its existing statements.

## LoggerArgumentGuardCodeFixProvider
- Requires a receiver that contains no call. The receiver appears twice in the rewritten code, and a call would run twice.

## MultiStringEqualsOrChainCodeFixProvider
- Tries comparison prefixes longest first. The global-qualified form must be matched before the shorter form, or it reads as a plain member name.
- Stays single-diagnostic and offers no fix-all. Two chains on the same operand need the same field name, and a batch merge would emit that field twice.
- Formats each captured literal with SymbolDisplay.FormatLiteral. The analyzer captures Token.ValueText, which is already unescaped. As a result, the escapes must be put back for valid C#.

## ParallelForPerItemBodyCodeFixProvider
- Declines the fix when another symbol named Partitioner is in scope. The rewrite writes Partitioner unqualified, and the added using would make the call ambiguous.
- Accepts only a positional call. The fix emits positional arguments. As a result, a named-argument call has no rewrite.
- Treats only a foreign Partitioner symbol as a blocker. The real System.Collections.Concurrent.Partitioner is usable because the rewrite names its own namespace.
- Declines a body parameter that shares the range parameter name. The rewrite declares its range parameter with that name. As a result, the two would collide.

## ReadonlyFieldLoopHoistCodeFixProvider
- Rewrites all targets in one ReplaceNodes pass over the original tree. That keeps every replacement on one tree identity.
- Replaces the whole member access when the identifier is its name. `this._items` and `C._items` then rewrite as one node, while a receiver identifier such as `_items` in `_items.Length` rewrites itself.
- Emits the field type through ToMinimalDisplayString. That keeps the type arguments and qualifies the name only when it is out of scope.

## ReflectionLookupHoistCodeFixProvider
- Hoists the reported lookup into a var local declared immediately before the loop and replaces the call with that local. The local name derives from the lookup method name with a member-wide collision check and no numeric fallback.
- Declines when the loop reassigns a value the lookup reads. An out argument in the body counts as a reassignment, because the per-iteration proof of the analyzer reads only assignment statements.
- Declines a lookup whose statement discards the result. The hoisted local would be unused, so the fix would trade one warning for another.
- Accepts the shipped hoist trade-off. The lookup then runs before the first iteration, so a metadata exception can fire one iteration earlier than before.

## RedundantHashSetInFrozenSetCodeFixProvider
- Rewrites only a bare HashSet creation. A capacity, comparer, or collection initializer carries behavior the rewrite would drop, and a collection expression has no type of its own.

## RegexInstanceHoistCodeFixProvider
- Moves a creation that initializes a loop local out of the loop together with its declaration. The original variable name survives, and the same value is visible at the declaration point of every iteration.
- Hoists every other creation into a unique var local declared immediately before the loop and replaces the creation with that local.
- Declines when the loop reassigns a value the creation reads. An out argument in the body counts as a reassignment, because the per-iteration proof of the analyzer reads only assignment statements.
- Declines when a lambda or a local function captures the loop local. The hoisted declaration would outlive the loop, and the capture would then read the same instance across iterations.
- Declines a creation whose statement discards the result. The hoisted local would be unused, so the fix would trade one warning for another.
- Accepts the shipped hoist trade-off. The creation then runs before the first iteration, and a pattern exception can fire one iteration earlier than before.

## RuntimeRegexToGeneratedCodeFixProvider
- Rewrites only a constant pattern and a plain flag list. GeneratedRegex arguments must be compile-time constants.
- Places `partial` directly before the type keyword. The modifier position is a language requirement.
- Moves the leading trivia of the keyword to `partial` when the type has no other modifiers. The keyword owns the indentation and doc comments.

## SearchValuesHoistingCodeFixProvider
- Inserts the field after the last static field, because static initializers run in textual order. A field placed above a static field that the initializer reads would see the default value.
- Calls `FixSyntax.InsertFieldAsFirstMember` when the type has no static field.
- Offers no fix-all. The field name derives from the method name. The provider picks it against the type before the fix. Two tables in one method therefore get the same name, and a batch merge emits the field twice. Each single fix sees the earlier field.

## SelectManyToListCodeFixProvider
- Replaces a whole statement. A ToList call nested inside a larger expression cannot be replaced without dropping the rest of that expression.

## StringBuilderPoolCodeFixProvider
- Drops a capacity hint but never a seed string. Rent takes no seed, and a seed would change the resulting content, while a capacity hint only costs a later resize.

## StringBuilderCapacityCodeFixProvider
- Inserts the count the analyzer already computed as the initial capacity. The count helper only returns a name chain, so the fix never evaluates a call twice.
- Records that the house accepts a lower-bound capacity estimate. The count bounds the append iterations, and the builder can still grow once.
- Recomputes the loop and the count at fix time through the same helpers the analyzer reads. The reported diagnostic carries no count, and a stale count would rewrite a different loop.

## StringConcatInLoopCodeFixProvider
- Stays single-diagnostic and offers no fix-all. Two loops in one method would each pick the same builder name, and a batch merge would emit two declarations.
- Rewrites every concatenation on the local, not only the reported one. A second fix pass would otherwise declare a second builder for the same variable.
- Stops at a lambda, member declaration, or local function. A lambda can outlive the loop. As a result, a captured builder would be read before the appends run.
- Collects every local and parameter name in the member. A name declared later in the method, or inside the loop, still conflicts with a new local in an enclosing scope.

## StringFormatToInterpolationCodeFixProvider
- Escapes source syntax into the text token and keeps format-string content in the value text. Doubled braces belong to the value text.

## ThrowHelperDoesNotReturnCodeFixProvider
- Inserts the attribute before existing attributes and moves the member leading trivia to it. A documentation comment stays above the new attribute.
- Declines overrides, partial methods, and interface implementations. The declaration part owns a partial attribute, and an override contract belongs to the base member.
- Uses the minimal attribute name in scope and removes the `Attribute` suffix.

## ToCharArrayCodeFixProvider

- Drops the `ToCharArray` call when it is a `foreach` source or an element
  access receiver. Both shapes keep their behavior.
- Registers only for the two shapes that the analyzer reports, so no
  out-of-scope rewrite exists.

## SortHoistCodeFixProvider

- Hoists a statement-position `Sort` on `List<T>` or an array to before the
  enclosing loop. The analyzer proves the sort runs once per iteration, so the
  hoist removes the re-sort work without changing the result.
- Requires the receiver and every sort argument to stay invariant. The scan
  declines when the loop body mutates the receiver, calls a method on it, passes
  it as an argument, or aliases it, because any of those makes one sort wrong.
- Declines a LINQ sort, a sort inside an `if`, and an unbraced loop body. A
  LINQ sort in expression position has no hoistable statement, and a sort inside
  a conditional runs on a different schedule.
- Static `Array.Sort` resolves the scan target from the first argument, because
  the invocation has no instance receiver.
- Offers fix-all through the base batch provider. Two hoists in one member are
  independent statement moves.

## Declined fixes

Each rule below needs a batch boundary, a policy value, a type switch, or an
exception-timing decision. E128069 appears here because `SortInLoopAnalyzer`
owns it under Performance.

- E128069: The deque or prepend replacement is a caller choice.
- E128106: The correct bound is an application invariant.
- E128153: The deque replacement is a caller choice.
- E128180: The query shape and the batch boundary are application decisions.
- E128185: The batch boundary is an application decision.
- E128187: The degree of parallelism is a deployment policy value.
- E128203: The batch endpoint is an API decision.
- E128204: The batch command is an application decision.
- E128206: The wait or exit condition is a caller choice.
- E128211: The cancellation token source is a caller choice.
- E128213: The cached factory is a caller decision.
- E128214: The decompression policy is an application decision.
- E128216: The channel capacity is a deployment policy value.
- E128224: The replacement stream choice is a caller decision.
- E128230: The pipeline change is an application decision.
- E128247: The readonly struct conversion is a type decision.
- E128249: The collection replacement is a caller choice.
- E128253: Implementing equality changes the type contract.
- E128271: The replacement path is a caller decision.

Related: [Decision Records](summary.md) explains how to use this page.
