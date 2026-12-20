# Rule Details: Web Sweep E128415 to E128420

*Updated: 2026-12-20T13:13:01Z*

Detection shapes and repairs for the six rules added from the 2026-12-19 web
article sweep. The source list and the declined shapes live in
[web-article-sweep-2026-12-19.md](../analyzer-candidates/web-article-sweep-2026-12-19.md).
The README owns the severity and the table entries.

## E128415: StringBuilder snapshot through ToString plus Clear

Reports a local snapshot built as `new StringBuilder(source.ToString())` when a
later `source.Clear()` call clears the same source. A statement between the
declaration and the clear that references the source stays silent, because the
snapshot result is observable. The initializer must create a `StringBuilder`,
explicitly or implicitly, with one argument. The argument binds to
`StringBuilder.ToString()` with zero arguments.

The fix rewrites the initializer to `TypeName.MoveChunks(source)` and removes
the clear statement. It resolves the declared type through the semantic model
and emits an accessible, unannotated type name. The fix applies only when the
compilation declares `MoveChunks`.

Tests: `StringBuilderMoveChunksAnalyzerTests` and
`StringBuilderMoveChunksCodeFixTests`.

## E128416: IPAddress.TryParse with a discarded result

Reports `IPAddress.TryParse` and `IPAddress.TryParseUtf8` when the second
argument is an out discard and the result is consumed as a boolean. The boolean
contexts are an `if`, `while`, or conditional condition, a return, an arrow
expression body, an expression statement, a unary expression, or a binary
expression. A variable named `_` is not a discard and stays silent. The rule
registers only when `IPAddress` declares `IsValid`.

The fix forwards the input to `IPAddress.IsValid` for text or
`IPAddress.IsValidUtf8` for a byte span. The fix applies only when the
compilation declares the matching method.

Tests: `IpAddressIsValidAnalyzerTests` and `IpAddressIsValidCodeFixTests`.

## E128417: Prefix-count loop reimplements CommonPrefixLength

Reports a `while` loop with exactly three conjuncts. One conjunct compares both
elements of the two receivers at the same local index. The other two bound that
index by both receiver lengths. The body holds one increment expression:
`i++`, `++i`, `i += 1`, or `i = i + 1`. The two receivers are a string, a
one-dimensional array, a `Span<T>`, or a `ReadOnlySpan<T>`. Both receivers must
have the same element type. The local index must have a constant-zero
initializer.

The fix replaces the loop with
`i = MemoryExtensions.CommonPrefixLength(left, right)` and adds the `System`
using when it is missing. String operands receive `.AsSpan()`. The fix applies
only when the compilation declares `CommonPrefixLength`.

Tests: `CommonPrefixLengthLoopAnalyzerTests` and
`CommonPrefixLengthLoopCodeFixTests`.

## E128418: First-match loop reimplements a MemoryExtensions search

Reports an indexed `for` loop over a string, a `char` array, a `Span<char>`, or
a `ReadOnlySpan<char>` when the statement right after the loop is `return -1`
and the loop body is one `if` without `else` that returns the index. The
condition has one of these shapes:

- `!char.IsWhiteSpace(receiver[i])` where the single argument is
  `receiver[i]` and the method is static `System.Char.IsWhiteSpace`.
- `receiver[i] >= low && receiver[i] <= high`.
- `receiver[i] is >= low and <= high`.

Both comparisons in a range check must read the same receiver. Range bounds
must be `char`-typed movable expressions or in-range integer constants. They
must not call, assign, index, read a property, or mention the loop index.

The fix replaces the loop and the `-1` return with a direct `return` of
`IndexOfAnyExceptWhiteSpace()` or `IndexOfAnyInRange(low, high)`. A string or
array receiver gets `.AsSpan()`. Integer constants get a `char` cast. The fix
applies only when the compilation declares the matching `MemoryExtensions`
search method.

Tests: `IndexOfAnyLoopAnalyzerTests` and `IndexOfAnyLoopCodeFixTests`.

## E128419: Closed type serialized without InferClosedTypePolymorphism

Reports a generic `JsonSerializer.Serialize`, `Deserialize`, `SerializeAsync`,
or `DeserializeAsync` call when the type argument is a `closed` type and the
options do not set `InferClosedTypePolymorphism` to `true`. A type counts as
closed when a declaring syntax carries the `closed` modifier. The call must
bind an `options` parameter. An options object initializer with the property set
to `true` stays silent.

The fix has three forms. A call with no options argument inserts
`options: new JsonSerializerOptions { InferClosedTypePolymorphism = true }`. An
options object initializer gets the assignment when the property is absent. A
`false` literal flips to `true`. A variable options argument keeps the report
and offers no fix. The fix applies only when the compilation declares the
property.

Tests: `InferClosedTypePolymorphismAnalyzerTests` and
`InferClosedTypePolymorphismCodeFixTests`.

## E128420: HybridCache entry created without explicit options

Reports a `HybridCache.GetOrCreateAsync` call with no argument bound to a
parameter whose type is `HybridCacheEntryOptions` or whose name is `options`.
The entry then follows the cache default expiration policy. The rule registers
only when `HybridCache` resolves.

No code fix applies, because the expiration value is a caller decision.

Tests: `HybridCacheOptionsAnalyzerTests`.

## Related

- [rule-details-performance-spans.md](rule-details-performance-spans.md): E128255 and the unary Math widening
- [rule-details-reliability-json.md](rule-details-reliability-json.md): other JSON reliability rules
- [authoring.md](authoring.md): rule registration and test layout
