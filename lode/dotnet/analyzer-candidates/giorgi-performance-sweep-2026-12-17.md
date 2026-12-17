# Giorgi .NET Performance Sweep 2026-12-17
*Updated: 2026-12-17T18:02:49Z*

Read of the six-part DuckDB.NET performance series by Giorgi Dalakishvili. The
series covers a data reader, an appender, decimal handling, scalar and table
functions, a store-forwarding stall, and a closing post on finding hidden
performance problems.

## Sources

- [Finding hidden performance problems in .NET](https://www.giorgi.dev/dotnet/finding-hidden-performance-problems-in-dotnet/)
- [Data reader performance](https://www.giorgi.dev/database/duckdb-net-1-5-6-1-data-reader-performance/)
- [Appender performance](https://www.giorgi.dev/database/duckdb-net-1-5-6-1-appender-performance/)
- [Decimal performance](https://www.giorgi.dev/database/duckdb-net-1-5-6-1-decimal-performance/)
- [Function performance](https://www.giorgi.dev/database/duckdb-net-1-5-6-1-function-performance/)
- [Store-forwarding stall](https://www.giorgi.dev/database/duckdb-net-1-5-6-1-store-forwarding-stall/)

## Method

1. List every source-level shape that the articles measure or recommend.
2. Compare each shape against the shipped rules in `src/E128.Analyzers/README.md`.
3. Compare each shape against the installed analyzer packages and the compiler.
4. Score the open shapes on the register rubric: frequency 0 to 2, coverage gap
   0 to 1, expressibility 0 to 1, and value 0 to 1.
5. Keep the open shapes in [index.md](index.md). Record owned and rejected
   shapes below.

The series uses JIT listings and hardware counters. Some findings belong to the
JIT and have no source-level shape. This sweep records them so a later session
does not score them again.

## Shipped Rules

All fifteen candidates shipped or widened a rule. Twelve are new rules from
E128399 to E128410. Three widen E128084, E128207, and E128217. Detection shapes
and fix limits live in
[rule-details-performance-hot-path.md](../analyzers/rule-details-performance-hot-path.md),
[rule-details-performance-list-loops.md](../analyzers/rule-details-performance-list-loops.md),
and [rule-details-performance-tier2.md](../analyzers/rule-details-performance-tier2.md).

| ID      | Rule | Code fix |
| ------- | ---- | -------- |
| E128399 | Struct compared without `IEquatable<T>` | No |
| E128400 | Generic `switch` over `T` boxes nullable and enum values | No |
| E128401 | Interpolated exception message built inline in a hot method | Yes |
| E128402 | Throw helper without `[DoesNotReturn]` | Yes |
| E128403 | `decimal.GetBits(value)` allocating overload | Yes |
| E128404 | `Convert.ChangeType` inside a loop | No |
| E128405 | `Expression.Lambda(...).Compile()` in generic code | No |
| E128406 | `stackalloc` byte buffer written and read through `BitConverter` | No |
| E128407 | `BigInteger` arithmetic in a 128-bit conversion | No |
| E128408 | `ConcurrentDictionary.GetOrAdd` factory captures a per-call argument | Yes |
| E128409 | Non-generic `IEnumerator` or `IEnumerable` enumeration | No |
| E128410 | Generic virtual method call on a hot path | No |

Widened rules:

| ID      | Rule | Code fix |
| ------- | ---- | -------- |
| E128084 | `foreach` over `List<T>` with value-type elements | Yes, rewrite to `AsSpan` |
| E128207 | Allocating `Type` queries in a loop | Yes, hoist call |
| E128217 | 16-byte structs passed or returned by value | Yes for parameters |

## Open Candidates

No open candidate remains from this sweep.

## Candidate Notes

All candidate notes moved to the rule detail files named above.

## Owned and Rejected Shapes

- **Unsealed reader class.** E128005 reports a source class with no derived
  types. The remaining generic virtual lookup is the row above.
- **Reflection lookup, enum reflection, and Activator in a loop.** E128207,
  E128339, and E128213 own these shapes.
- **Collection filled in a loop with a known count.** E128205 owns the presize
  shape. A collection created through `Activator.CreateInstance` per row stays
  outside the loop rules because no loop proves the frequency.
- **`(T)(object)` box and unbox cast.** ClrHeapAllocationAnalyzer reports the
  pair, but the JIT folds it when `typeof(T)` is constant. A rule would report
  correct code.
- **Switch on `object` that returns `object`.** The boxing is the contract of
  the method. The series flags the caller that routes a typed read through it,
  not the method itself.
- **`stackalloc` in a hot helper.** E128341 asks for stackalloc for a small fixed
  buffer, and E128109 owns its safety limits. A rule that forbids stackalloc in
  hot code would conflict with both.
- **Store-forwarding stall from JIT-built nullable or decimal locals.** The
  stores are compiler generated. No source-level pattern predicts them except
  the stackalloc round trip above.
- **Large stack frame from rare locals.** No static boundary separates a hot
  path from a rare branch. Moving the rare work to a helper stays a review
  decision.
- **Duplicate bounds check after a guard helper.** The JIT codegen issue has no
  reliable source shape. The unsigned range check and the `[DoesNotReturn]`
  helper are idioms, not defects.
- **Per-value native call or DateOnly conversion.** The alternative arithmetic
  is library specific. No general rule can prove that a native call has a
  managed equivalent.
- **Decimal rescale, 28-digit decimal division, and string append layout.**
  These are numeric and native memory library choices. They do not generalize
  to service code.
- **Rider and Visual Studio messages.** The efficient struct equality warning
  is an IDE diagnostic. The E128 row above is the package-level owner.

## Related

- [index.md](index.md): open register
- [catalog.md](catalog.md): settled rule table
- [skipped-decisions.md](skipped-decisions.md): declined shapes and reasons
- [performance-sweep.md](performance-sweep.md): earlier performance practice sweep
