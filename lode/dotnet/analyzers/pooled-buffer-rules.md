# Pooled Buffer and stackalloc Rules
*Updated: 2026-12-30T18:02:34Z*

Reliability analyzers guard buffer memory. All report at Warning. E128109,
E128110, and E128270 ship a code fix. E128111 ships no code fix.
See also [code-fix-patterns.md](code-fix-patterns.md) and the E128070 section in
[analyzers.md](../analyzers.md).

## E128109: stackalloc Safety

`StackAllocSafetyAnalyzer` flags a `stackalloc` expression in three cases:

- It sits inside a loop. The loop walk stops at a member, lambda, or local function.
- Its constant size is above 1024 bytes. Element size comes from a primitive table. An unknown type counts as 1 byte.
- Its length is not constant and has no guard. `Math.Min`, `Math.Clamp`, and equality bounds such as `length == 1024` count as guards. A conditional expression or an `if` statement counts only when its condition tests a name used in the length.
- It is assigned to a pointer. A `Span<T>` or `ReadOnlySpan<T>` target gives bounds checks.

Rationale: stack space is not reclaimed until the method returns.

`StackAllocSafetyCodeFixProvider` changes the pointer target to `Span<T>`. The fix
applies only when the pointer variable has one declarator, sits outside a loop,
and is used with an indexer alone. Every index must convert implicitly to `int`,
because a pointer accepts a `uint` or `long` index and a `Span<T>` does not.
Taking `&buffer[i]` blocks the fix. Any other use keeps the diagnostic and offers no fix.

```csharp
Span<byte> buffer = length <= 256 ? stackalloc byte[length] : new byte[length];
```

## E128110: Zero a Pooled Buffer Before Return

`PooledBufferZeroingAnalyzer` enforces the AGENTS.md section "Pooled Buffers (Required)".
It flags `ArrayPool<T>.Return(buffer)` unless the code first calls
`CryptographicOperations.ZeroMemory` on the whole array in one of two shapes:

- A direct statement earlier in the same `finally` block.
- The statement immediately before `Return` in an `if` block. This shape returns the buffer only on an explicit completion path.

A zero call in a loop or lambda does not count.

- The zero call may pass `buffer`, `buffer.AsSpan()`, `MemoryExtensions.AsSpan(buffer)`, or `MemoryMarshal.AsBytes` of one of those.
- A slice such as `buffer.AsSpan(0, used)` does not count.
- `Return(buffer, clearArray: true)` does not count.
- `MemoryPool<T>` is not checked. Follow the AGENTS.md rule by hand there.

Invariant: return in `finally` only when every consumer is finished. When work can outlive a failure, keep the buffer on that path. Zero and return it only on the completion path.

`PooledBufferZeroingCodeFixProvider` inserts a whole-array clear before the flagged
`Return` in its `finally` block. It uses `MemoryMarshal.AsBytes` for an unmanaged
element type other than `byte`. It declines an element type that holds references,
a buffer expression other than a name, and a `Return` with no enclosing `finally`.

## E128111: Use After Return

The same analyzer reports E128111 when a statement after `Return` reads or writes the buffer.
The scan covers the statements that follow the `Return` statement in each enclosing block.
A reassignment of the buffer stops the scan. After `Return` the pool may hand the array to another caller.
Return from a `finally` block only when no other thread or pending async operation uses the buffer.

```csharp
try { /* use buffer */ }
finally
{
    CryptographicOperations.ZeroMemory(buffer);
    ArrayPool<byte>.Shared.Return(buffer);
}
```

## E128270: Rented Buffer Never Returned

`PooledBufferLeakAnalyzer` flags a local variable assigned from `ArrayPool<T>.Rent(...)`
when the enclosing member, local function, or lambda holds no `Return` call for it
and does not return it. The scan covers the whole enclosing declaration, including
nested lambdas and local functions.

Silent cases:

- The rent result is passed inline and never stored in a local.
- The result is stored in a field or a property.
- The `Rent` call binds to a pool type other than `ArrayPool<T>`.

Limit: the rule matches the buffer symbol by equality. A `Return` through an alias
such as `var copy = buffer; Return(copy);` does not clear the report.

The fix wraps the statements after `Rent` in a `try` block and returns the buffer in `finally`. It emits a clear when the consumer compilation carries `CryptographicOperations` and the element type supports whole-array zeroing.

The fix requires a single local declaration or a standalone assignment to a non-`ref` local. It accepts `ArrayPool<T>.Shared` or a pool local or parameter that the block does not write or capture. Later buffer uses must stay in the wrapped block and consist only of element assignments or `Length` reads.
