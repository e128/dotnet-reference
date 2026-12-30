# Performance Rule Details: Tier 2
*Updated: 2026-12-30T00:45:37Z*

Detection shape for performance rules E128211 to E128217. The earlier
performance rules live in [rule-details-performance.md](rule-details-performance.md).

## Rules

### E128211: `Task.Delay` in a loop without a token

Flags `Task.Delay` inside a loop body when the resolved overload has no
`CancellationToken` parameter. The wait does not observe cancellation.

A call whose overload carries a `CancellationToken` stays silent. So does a loop
that reads `IsCancellationRequested` or `ThrowIfCancellationRequested`, or passes
a token to a call, in the condition or the body. A token that the loop only
names does not silence the rule. `Thread.Sleep` is not this rule.

No code fix. The token source is a caller decision.

### E128212: `ToCharArray` used only to index or iterate

Flags `string.ToCharArray()` when the result is the direct `foreach` source or
the receiver of an element access. The copy serves no purpose.

An array assigned to a local or passed to a method stays silent.

Code fix drops the call when it is a `foreach` source or an element access
receiver.

### E128213: `Activator.CreateInstance` inside a loop

Flags `Activator.CreateInstance` inside a loop body. Reflection runs on every
iteration.

A `for` loop with a compile-time constant bound stays silent, because the total
work is bounded.

No code fix. The cached factory shape is a caller decision.

### E128214: HTTP handler without automatic decompression

Flags `new HttpClientHandler()` and `new SocketsHttpHandler()` when neither the
object initializer nor a later assignment on the same local sets
`AutomaticDecompression`. The default is `DecompressionMethods.None`.

A derived handler type stays silent because its constructor may set the property.
A private field initializer reports when no declaration of the containing type
sets the property or reassigns the field. A field set in a constructor and a
non-private field stay silent.

No code fix. The decompression method set is a caller decision. The rule text
warns that decompression applies to every origin the handler reads.

### E128215: `StringBuilder` without capacity for a known append count

Flags `new StringBuilder()` with no arguments when the next statement is a loop
that calls `Append` or `AppendLine` on the builder and the loop count is known.

The count comes from the `foreach` source or a `Count` or `Length` bound in a
`for` condition. The source expression must be a chain of names, not a call. A
loop with a `break` that exits this loop stays silent. So does an append inside a
lambda or local function, and a capacity set in an object initializer. A
constructor with a capacity or an initial string stays silent.

The count query and the next-statement walk live in `LoopCount`, shared with
E128205.

The fix inserts the known count as the capacity argument. The estimate stays a lower bound, and an underestimate only costs a later growth.

### E128216: Unbounded channel

Flags `Channel.CreateUnbounded<T>()`,
`Channel.CreateUnboundedPrioritized<T>()`, and a `BlockingCollection<T>`
constructor with no capacity. These queues grow without limit when producers
outrun consumers.

No code fix. The capacity and full-mode policy are caller decisions.

### E128217: Large struct passed or returned by value

Flags a parameter of a struct of at least 16 bytes passed by value, and a hot
helper that returns such a struct by value. The size sums instance fields,
counts a reference or pointer field as 8 bytes, and handles fixed buffers,
inline arrays, nullable returns, and enums.

Known 16-byte framework structs such as `decimal`, `Guid`, `Int128`, and
`UInt128` report. Other framework structs stay silent. A returned struct reports
for a known 16-byte framework struct or for a source struct returned from an
expression-bodied or single-statement helper. The return must yield existing
storage, such as a field, an array element, a ref-returning member, or a ref
parameter. A fresh value stays silent, including a constructor call, a `with`
expression, a literal, a `default`, and a value-returning call. A helper that
only throws also stays silent. The return diagnostic message asks for a
reference type or a reference return, not `in`.

The message reports a lower bound, because the estimate ignores padding. A
self-referential or deeply nested struct stops at a fixed depth instead of
recursing without end.

Exclusions:
- An `in`, `ref`, `out`, `params`, or `this` parameter.
- A nullable parameter such as `decimal?`. `Nullable<T>` is a mutable struct,
  so E128020 rejects `in T?` and the parameter has no legal fix.
- An override, an interface declaration, or an interface implementation, where
  the signature is fixed.
- An `async` method or an iterator. The `in` modifier is illegal there, and the
  only remedy does not compile.
- An explicit-layout struct, whose fields overlap.
- A SIMD or `System.Numerics` type.

The code fix adds `in` to the parameter and to each call-site argument that can
take `in`: a local, a parameter, a field, an array element, or `this` inside a
struct. An expression, a constant, and a property argument keep
the by-value call. The fix declines a mutable struct type, a nullable struct, an
externally visible method, a `partial`, `virtual`, `abstract`, `override`,
`extern`, or `new` method, a constructor, an operator, a declaration without a
body, a parameter the body captures, assigns, increments, or passes as `ref` or
`out`, and a method any code uses outside an invocation argument. A return
diagnostic has no fix. See
[code-fixers-performance.md](../../decisions/code-fixers-performance.md).

## Related

- [rule-details-performance.md](rule-details-performance.md): performance rules
  E128203 to E128210
- [performance.md](performance.md): analyzer hot-path rules
