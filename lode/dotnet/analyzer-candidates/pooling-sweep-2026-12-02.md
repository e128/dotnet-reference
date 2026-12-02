# Pooling Review Sweep 2026-12-02
*Updated: 2026-12-02T14:14:44Z*

Read of the 2026-12-01 pool, stack, and span article against the shipped rules.
Two rules shipped: E128270 and E128271. Three shapes were declined. One
existing rule gained a recursion caveat.

For a 16-byte buffer, the article measured 11.0 ns for a heap array, 24.7 ns
for an `ArrayPool` rent, and 6.1 ns for `stackalloc`. The lesson is to choose
storage by size and lifetime, and to measure the path.

## Shipped

- **E128270** for a rent with no `Return` and no ownership transfer. See
  [pooled-buffer-rules.md](../analyzers/pooled-buffer-rules.md).
- **E128271** for `new MemoryStream(bytes).ToArray()`, which copies the array.
  It reports at info, because the copy is sometimes the ownership boundary.

E128109 states that its 1024-byte cap counts one frame, so a recursive method
needs a lower cap. E128070 already caps a single rent argument.

## Declined

### Pool Rental That Grows Inside a Loop

**Pattern**: a writer rents a larger pool buffer on each save, such as
`Rent(serialized.Length)` in a loop, and leaves the previous oversized buffer
in the pool.

**Why skipped**: score 2/5 (frequency 0, coverage gap 1, expressibility 0,
value 1). E128070 already caps one `Rent` argument. The open question is
whether the size grows across iterations and where renting stops. Roslyn
cannot prove growth through a field without whole-method dataflow, and the
fallback belongs to the caller. The sizing advice in
[C# Conventions](../csharp-conventions.md) covers the remedy.

**Evidence**: one case study in the source article, with no site in this
repository.

### Pooled Buffer Held Across an Await or Pending Work

**Pattern**: a rented buffer stays checked out while a task, timer, or event
handler still reads it, or the buffer is stored in a field for later work.

**Why skipped**: score 2/5 (frequency 0, coverage gap 1, expressibility 0,
value 1). E128111 reads statement order after `Return`. A later `await` does
not prove that a concurrent reader outlives the return. A field store is the
ownership transfer that the article asks the author to state. The rule would
report lawful patterns.

### Non-literal `Encoding.GetBytes(string)` Copy

**Pattern**: `Encoding.UTF8.GetBytes(value)` on a non-literal string in a hot
path, where a destination `Span<byte>` overload avoids the array.

**Why skipped**: score 2/5 (frequency 0, coverage gap 1, expressibility 0,
value 1). The destination form needs a buffer and a byte count that the caller
owns, so no local rewrite applies. E128141 covers the literal form, and
E128209 covers `GetBytes(...).Length` inside a loop.

## Not a Rule

No analyzer shape exists for measurement advice. This repository has no
production pooling path, so no pooling microbenchmark was added. The advice
lives in [C# Conventions](../csharp-conventions.md).
