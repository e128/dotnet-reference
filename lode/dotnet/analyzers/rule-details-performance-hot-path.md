# Performance Rule Details: Hot Path
*Updated: 2026-12-20T13:13:01Z*

Detection shape for the hot-path performance rules E128399 to E128411. The
source series lives in
[giorgi-performance-sweep-2026-12-17.md](../analyzer-candidates/giorgi-performance-sweep-2026-12-17.md).

## E128399: Struct equality uses default ValueType.Equals

The analyzer resolves `System.IEquatable<T>` at compilation start and registers
operation actions for binary and invocation nodes.

A binary `==` or `!=` reports when both operand types are the same source struct
without `IEquatable<T>`. An instance `Equals` call reports when the bound method
is `Object.Equals(Object)` or `ValueType.Equals(Object)` and the receiver is
that struct. A static `Object.Equals` call reports when both argument types,
after implicit conversion removal, are the same source struct.

`List<T>` instance methods `Contains`, `IndexOf`, `LastIndexOf`, and `Remove`
report when `T` is that struct. `Enumerable.Contains` reports for the same
element type when the two-argument overload binds.

Exclusions:

- A struct that implements `IEquatable<T>` for itself.
- A value tuple and a record struct, which carry generated equality.
- A struct declared outside the compilation.
- A struct with its own typed `Equals(T)` method, where the call does not bind
  to `Object.Equals` or `ValueType.Equals`.
- A class operand or a mixed-type comparison.

The rule has no code fix, because the remedy adds a type member. E128253 owns
the dictionary, set, and concurrent dictionary key creation shape.

## E128400: Generic switch boxes nullable and enum values

The analyzer registers `SwitchExpression` and `SwitchStatement` syntax actions.
The governing expression must have a type parameter type that is not known to
be a reference type.

The rule reports when an arm tests a concrete type pattern. It covers type,
declaration, recursive, parenthesized, and binary pattern forms. A concrete type
is any type other than `object` and a type parameter. A catch-all arm and an arm
that tests the type parameter itself stay silent.

The rule has no code fix. The remedy tests nullable `T` before the switch or
moves the dispatch to plain virtual overloads.

## E128401: Interpolated exception message built inline in a hot method

The analyzer registers `ThrowStatement` nodes and is gated on
`DoesNotReturnAttribute`. The throw expression must create a type derived from
`System.Exception` with an interpolated string argument.

The enclosing function is the nearest method, constructor, operator, accessor,
or local function. A throw inside a lambda or local function below that function
stays silent, and so does a throw inside a catch or finally clause.

The method is a hot path when either rule holds:

1. The function carries `MethodImplOptions.AggressiveInlining`.
2. The function returns a value, contains no loop or switch, has at most eight
   statements, and has a return statement with an expression before the throw.

The code fix moves the throw into a private helper on the containing type. The
helper carries `[DoesNotReturn]` and returns the enclosing function type when
that type is not `void`. The call site becomes `return ThrowX();` or `ThrowX();`.
The fix declines a throw that is not in a statement list, a throw with a
directive, a type declaration that is an interface, an async or iterator
function, a by-reference return type, a message that references a local,
parameter, range variable, or type parameter, and a helper name with no free
suffix. It uses an instance helper when the message reads an instance member.

## E128402: Throw helper method lacks `[DoesNotReturn]`

The analyzer registers `MethodDeclaration` nodes and is gated on
`DoesNotReturnAttribute`. A method qualifies when it has a body, is not async,
contains no return or yield statement, and its final statement always throws.
The final statement can be a throw, a block whose last statement always throws,
an `if` whose two branches always throw, or an expression statement that throws.

A method that already carries `[DoesNotReturn]` stays silent. The code fix adds
the attribute before existing attributes and moves the leading trivia, including
a documentation comment, to the new attribute. It declines partial methods,
overrides, and interface implementations.

## E128403: decimal.GetBits allocates an int array

The analyzer registers invocation operations and is gated on the
`decimal.GetBits(decimal, Span<int>)` member. It reports the one-argument
overload on `System.Decimal`.

The code fix rewrites a `var` local initialized by the call into a
`System.Span<int>` local over `stackalloc int[4]` and inserts the span call.
The local must sit in a statement list, outside a loop, an async method, and an
iterator. Every local reference must be an element access or `.Length`. The fix
declines an explicit array type, a named argument, an escaping or reassigned
local, a local captured by a nested function, and a statement with directives or
comments.

## E128404: Convert.ChangeType inside a loop

The analyzer resolves `System.Convert` at compilation start and registers
invocation nodes. It reports a static `Convert.ChangeType` call inside a loop
body unless the loop has a compile-time constant bound. The rule has no code
fix, because the typed conversion depends on the target type.

## E128405: Expression delegate compiled once in generic code never tiers

The analyzer resolves `System.Linq.Expressions.Expression`,
`Expression<TDelegate>`, and `LambdaExpression`. It reports a parameterless
`Compile()` call on `Expression<TDelegate>` or `LambdaExpression` whose receiver
is a direct `Expression.Lambda` invocation inside a generic type, method, or
local function. An interpreted `Compile(bool)` call and a non-generic context
stay silent. The rule has no code fix.

## E128406: Stackalloc byte buffer round-trip through BitConverter

The analyzer resolves `System.BitConverter`,
`System.Buffers.Binary.BinaryPrimitives`, `Span<T>`, and `ReadOnlySpan<T>`. It
registers local declaration statements with a single stackalloc initializer and
a `Span<byte>` or `ReadOnlySpan<byte>` type.

The analyzer reports the stackalloc expression when the same method body writes
the buffer with `BitConverter.TryWriteBytes` or `BinaryPrimitives.Write*` and
reads it with `BitConverter.To*` or `BinaryPrimitives.Read*` through the first
argument. A buffer that is only written or only read, and a read or write on a
different local, stay silent. The rule has no code fix, because the replacement
depends on the value layout.

## E128407: BigInteger arithmetic in a 128-bit conversion

The analyzer gates on `System.Numerics.BigInteger` and at least one of
`System.Int128` or `System.UInt128`. It reports `BigInteger.Pow`, `DivRem`, the
static arithmetic methods, object construction, and binary arithmetic on
`BigInteger`.

A report needs an unbounded loop body or a conversion helper. A helper is a
method, accessor, or local function whose name starts with `To`, `From`, or
`Convert`, whose signature mentions a 128-bit, decimal, or GUID type, or whose
body names `Int128` or `UInt128`. A static field initializer stays silent. The
rule has no code fix.

## E128408: ConcurrentDictionary.GetOrAdd factory lambda captures a per-call argument

The analyzer gates on the three-parameter `GetOrAdd<TArg>` overload. It reports
a two-argument `GetOrAdd(key, factory)` call whose factory lambda captures a
local or parameter from the enclosing scope. A static lambda, a lambda that
captures only a field or constant, and a `nameof` argument stay silent.

The code fix rewrites to
`GetOrAdd(key, static (key, arg) => ..., captured)`. It requires one captured
symbol and chooses a unique state parameter name. The fix declines multiple
captured symbols, named arguments, lambda directives, instance-state reads, and
writes to the captured symbol.

## E128409: Non-generic enumerator boxes value-type elements

The analyzer resolves `System.Collections.IEnumerable` and
`System.Collections.IEnumerator`. It reports a `foreach` over `IEnumerable` and
a `MoveNext` call on `IEnumerator`. Generic enumerators and a custom type with
a `MoveNext` method stay silent. The rule has no code fix.

## E128410: Generic virtual method call on a hot path

The analyzer collects candidate calls during compilation and reports at
compilation end when a source class has an override of the method. It also
reports interface calls and calls whose method or receiver comes from metadata.
A sealed receiver, a sealed override, a value type receiver, and a non-generic
or non-virtual method stay silent.

A call is on a hot path when it sits in an unbounded loop body, an
`AggressiveInlining` method, or a short value-returning helper of at most eight
statements and no loop or switch. An `AggressiveInlining` method qualifies
regardless of its return type. The rule has no code fix.

## E128411: Async method over a synchronously completed ValueTask

The analyzer reads operation blocks for an `async` ordinary method that returns
`Task<T>`. The method must hold one `await` over a non-generic
`System.Threading.Tasks.ValueTask`, with an optional `ConfigureAwait` call. The
await must be a top-level expression statement after at least one earlier
statement in the method block.

The method builds a state machine on every call even when the `ValueTask`
completed synchronously. Check `IsCompletedSuccessfully` in a non-async entry
method, return `Task.FromResult` when it is true, and await in a helper
otherwise. The rule has no code fix, because the rewrite changes where
exceptions surface and the helper shape is a design choice.

Exclusions:

- A non-generic `Task` return, a `ValueTask<T>`, or another awaited type.
- A second await, including `await foreach` and `await using`.
- An await inside `try`, a loop, a lambda, or a local function.
- An await with no preceding statement, such as the helper of a fast path.

## Tests

- `StructEqualityWithoutEquatableAnalyzerTests`
- `GenericSwitchBoxingAnalyzerTests`
- `InlineInterpolatedThrowAnalyzerTests`
- `InlineInterpolatedThrowCodeFixTests`
- `ThrowHelperWithoutDoesNotReturnAnalyzerTests`
- `ThrowHelperDoesNotReturnCodeFixTests`
- `DecimalGetBitsAllocationAnalyzerTests`
- `DecimalGetBitsSpanCodeFixTests`
- `ConvertChangeTypeInLoopAnalyzerTests`
- `ExpressionCompileInGenericCodeAnalyzerTests`
- `StackAllocBitConverterRoundTripAnalyzerTests`
- `BigInteger128BitConversionAnalyzerTests`
- `BigInteger128BitConversionAnalyzerBranchCoverageTests`
- `ConcurrentDictionaryGetOrAddClosureAnalyzerTests`
- `ConcurrentDictionaryGetOrAddClosureCodeFixTests`
- `NonGenericEnumeratorBoxingAnalyzerTests`
- `GenericVirtualMethodCallAnalyzerTests`
- `GenericVirtualMethodCallAnalyzerBranchCoverageTests`
- `ListGetRangeForeachAnalyzerTests`
- `ListGetRangeForeachCodeFixTests`
- `ReflectionLookupWideningAnalyzerTests`
- `ReflectionLookupWideningCodeFixTests`
- `LargeStructByValueWideningTests`
- `LargeStructByValueReturnCodeFixTests`
- `AsyncValueTaskMethodAnalyzerTests`

## Related

- [performance.md](performance.md): analyzer hot-path rules
- [rule-details-performance.md](rule-details-performance.md): performance rules E128203 to E128210
- [rule-details-performance-tier2.md](rule-details-performance-tier2.md): performance rules E128211 to E128217
- [analyzer-performance.md](../../decisions/analyzer-performance.md): analyzer decision rationale
- [code-fixers-performance.md](../../decisions/code-fixers-performance.md): fixer decision rationale
